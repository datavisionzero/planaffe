package cmd

import (
	"bytes"
	"context"
	"crypto/sha256"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net/http"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
	"time"

	"github.com/google/uuid"
	"github.com/spf13/cobra"

	"github.com/datavisionzero/planaffe/src/cli/internal/api"
	"github.com/datavisionzero/planaffe/src/cli/internal/client"
	"github.com/datavisionzero/planaffe/src/cli/internal/config"
	"github.com/datavisionzero/planaffe/src/cli/internal/exit"
	"github.com/datavisionzero/planaffe/src/cli/internal/version"
)

func newWatch(g *globals) *cobra.Command {
	var once bool
	var wait int32
	var labels []string
	var configPath, name, driver string
	cmd := &cobra.Command{
		Use:   "watch [--config FILE] [--name NAME] [--driver DRIVER | -- COMMAND [ARG...]]",
		Short: "Run a local coding agent on ready issues, one claim at a time.",
		RunE: func(cmd *cobra.Command, args []string) error {
			if driver != "" {
				preset, ok := driverCommands[driver]
				if !ok || len(args) != 0 {
					return &config.UsageError{Message: "choose one --driver (codex, claude, antigravity, opencode), or pass a command after --"}
				}
				args = preset
			} else if len(args) == 0 || cmd.ArgsLenAtDash() != 0 {
				return &config.UsageError{Message: "pass the local command and its arguments after --"}
			}
			if wait < 1 || wait > maximumServerWait {
				return &config.UsageError{Message: "--wait must be between 1 and 3600 seconds"}
			}
			command, err := exec.LookPath(args[0])
			if err != nil {
				return &config.UsageError{Message: err.Error()}
			}
			command, err = filepath.Abs(command)
			if err != nil {
				return err
			}
			cfg, c, err := g.loadConfig(int(wait), configPath != "")
			if err != nil {
				return err
			}
			ctx := cmd.Context()
			var root string
			var repositories []watchRepository
			if configPath != "" {
				if g.project != "" {
					return &config.UsageError{Message: "--project and --config cannot be combined"}
				}
				if !filepath.IsAbs(configPath) {
					configPath = filepath.Join(g.dir(), configPath)
				}
				root, repositories, err = readWatchConfig(configPath)
				if err != nil {
					return &config.UsageError{Message: err.Error()}
				}
				if _, err := exec.LookPath("git"); err != nil {
					return err
				}
				for _, r := range repositories {
					if r.base != "" {
						if _, err := runnerGit(ctx, g.dir(), "check-ref-format", "refs/heads/"+r.base); err != nil {
							return fmt.Errorf("invalid base branch %q", r.base)
						}
					}
				}
				// Issue keys are unique within an instance.
				instance := sha256.Sum256([]byte(cfg.URL))
				root = filepath.Join(root, fmt.Sprintf("%x", instance[:8]))
				if err := os.MkdirAll(root, 0700); err != nil {
					return err
				}
				lock, err := lockRunner(filepath.Join(root, "runner.lock"))
				if err != nil {
					return fmt.Errorf("cannot lock runner directory %s: %w", root, err)
				}
				defer lock.Close()
			} else {
				project, err := requireProject(cfg)
				if err != nil {
					return err
				}
				repo := cfg.Repo
				if repo == "none" {
					repo = ""
				}
				repositories = []watchRepository{{project: project, repo: repo, fallback: true}}
			}
			me, err := client.Checked(c.ReadMeWithResponse(ctx))
			if err != nil {
				return err
			}
			if me.JSON200.Kind != "agent" {
				return &client.Failure{Code: exit.Denied, Message: "watch needs an agent identity; set PLANAFFE_TOKEN to its agent token"}
			}

			var monitor *watchMonitor
			server := me.HTTPResponse.Header.Get(client.VersionHeader)
			older, _ := version.Compatible("0.22.0", server)
			if name != "" || driver != "" || !older || server == version.Dev {
				if name == "" {
					host, _ := os.Hostname()
					location := root
					if location == "" {
						location = g.dir()
					}
					sum := sha256.Sum256([]byte(host + "\x00" + location))
					name = fmt.Sprintf("runner-%x", sum[:4])
				}
				if driver == "" {
					driver = "custom"
				}
				var cancel context.CancelCauseFunc
				ctx, cancel = context.WithCancelCause(ctx)
				defer cancel(nil)
				monitor = &watchMonitor{client: c, id: uuid.NewSHA1(me.JSON200.Id, []byte(name)), signal: api.RunnerSignal{Name: name, Driver: driver, Session: uuid.New()}}
				closeSession, err := monitor.start(ctx, cancel)
				if err != nil {
					return err
				}
				defer func() {
					if err := closeSession(); err != nil {
						fmt.Fprintf(g.msg(), "Could not report runner disconnect: %v\n", err)
					}
				}()
			} else {
				driver = "custom"
			}
			fmt.Fprintf(g.msg(), "Watching %d repository mapping(s) as %s.\n", len(repositories), me.JSON200.Name)
			serverWait := &wait
			if len(repositories) > 1 {
				serverWait = nil
			}
			index, empty := 0, 0
			for ctx.Err() == nil {
				r := repositories[index]
				index = (index + 1) % len(repositories)
				next, err := client.Checked(c.TakeNextWithResponse(ctx, r.project, r.selection(labels, serverWait)))
				if err != nil {
					return err
				}
				issue := next.JSON200.Issue
				if issue == nil {
					empty++
					if empty < len(repositories) {
						continue
					}
					empty = 0
					if once {
						return emptyResult{}
					}
					if serverWait == nil {
						select {
						case <-ctx.Done():
							return ctx.Err()
						case <-time.After(time.Duration(wait) * time.Second):
						}
					}
					continue
				}
				empty = 0
				if issue.Key == "" || issue.Claim == nil || issue.Claim.Holder.Id != me.JSON200.Id || issue.Claim.ExpiresAt == nil || issue.Claim.Since.IsZero() {
					return fmt.Errorf("%s was returned without this agent's expiring claim", issue.Key)
				}
				fmt.Fprintf(g.msg(), "Starting %s for %s.\n", args[0], issue.Key)
				run := watchedRun{id: uuid.New(), outcome: "running"}
				if monitor != nil {
					if err := monitor.report(ctx, run, issue.Key); err != nil {
						return fmt.Errorf("report start for claimed %s: %w", issue.Key, err)
					}
				}
				err = runClaimed(ctx, g, c, cfg, *issue, r, root, command, args[1:], driver, &run)
				if monitor != nil {
					if err != nil {
						run.outcome = "failed"
						if ctx.Err() != nil {
							run.outcome = "interrupted"
						}
					}
					reportErr := monitor.report(context.WithoutCancel(ctx), run, issue.Key)
					if reportErr != nil {
						return errors.Join(err, fmt.Errorf("report %s outcome for %s: %w", run.outcome, issue.Key, reportErr))
					}
				}
				if err != nil {
					fmt.Fprintf(g.msg(), "Runner stopped at %s. Inspect the checkout and the issue before restarting.\n", issue.Key)
					return err
				}
				if once {
					return nil
				}
			}
			return ctx.Err()
		},
	}
	cmd.Flags().StringVar(&driver, "driver", "", "use the built-in codex, claude, antigravity or opencode command and report usage")
	cmd.Flags().StringVar(&name, "name", "", "stable name on the Runners screen (assigned from machine and directory when omitted)")
	cmd.Flags().BoolVar(&once, "once", false, "wait one round and handle at most one issue")
	cmd.Flags().StringVar(&configPath, "config", "", "read repository mappings and manage issue worktrees")
	cmd.Flags().Int32Var(&wait, "wait", 60, "seconds per outbound wait")
	cmd.Flags().StringArrayVar(&labels, "label", nil, "only issues carrying this label; repeatable")
	return cmd
}

const watchInstructions = `Work on the one already claimed planaffe issue below in this checkout.
Follow the repository and project instructions. Take no other issue. The runner
handles all issue transitions. Leave progress logs on stderr. Return only one
JSON object on stdout, without a Markdown fence. When the work is ready for a
human to review, return {"review":"Markdown summary, verification, and any branch or PR"}.
When a human decision is needed, return {"question":"Progress so far and the specific question"}.

`

func runClaimed(parent context.Context, g *globals, c *client.Client, cfg config.Config, issue api.Issue, r watchRepository, root, command string, args []string, driver string, run *watchedRun) error {
	ctx, cancel := context.WithDeadline(parent, *issue.Claim.ExpiresAt)
	defer cancel()
	dir := g.dir()
	if root != "" {
		var err error
		dir, err = r.checkout(ctx, root, issue.Key)
		if err != nil {
			return fmt.Errorf("prepare checkout for %s: %w", issue.Key, err)
		}
		if _, err = currentClaim(ctx, c, issue); err != nil {
			return err
		}
		fmt.Fprintf(g.msg(), "%s on branch agent/%s in %s.\n", issue.Key, issue.Key, dir)
	}
	var prompt bytes.Buffer
	prompt.WriteString(watchInstructions)
	if err := json.NewEncoder(&prompt).Encode(issue); err != nil {
		return err
	}
	result := &driverOutput{driver: driver}
	child := exec.CommandContext(ctx, command, args...)
	child.Dir = dir
	child.Env = append(child.Environ(), "PLANAFFE_ISSUE="+issue.Key, "PLANAFFE_URL="+cfg.URL, "PLANAFFE_TOKEN="+cfg.Token)
	child.Stdin, child.Stdout, child.Stderr = driverPrompt(driver, &prompt), result, g.msg()
	configureRunnerProcess(child)
	child.WaitDelay = 2 * time.Second
	if err := child.Start(); err != nil {
		return err
	}
	finished := make(chan error, 1)
	go func() { finished <- child.Wait() }()
	ticker := time.NewTicker(15 * time.Second)
	defer ticker.Stop()
	for {
		select {
		case <-ticker.C:
			if _, err := currentClaim(ctx, c, issue); err != nil {
				cancel()
				<-finished
				return err
			}
		case err := <-finished:
			outcome, tokens, parseErr := result.finish()
			run.tokens = tokens
			if ctx.Err() != nil {
				return ctx.Err()
			}
			if err != nil {
				return fmt.Errorf("local command failed: %w", err)
			}
			if parseErr != nil {
				return parseErr
			}
			run.outcome = "review"
			if outcome.Question != "" {
				run.outcome = "question"
			}
			// Keep the agent's answer available to the operator even if the
			// instance is unreachable or refuses the following write.
			if err := json.NewEncoder(g.out()).Encode(map[string]any{"issue": issue.Key, "outcome": outcome}); err != nil {
				return err
			}
			return handIn(ctx, g.msg(), c, issue, outcome)
		}
	}
}

// Keep reading a noisy process until it exits without buffering its transcript.
// The API accepts one MiB of Markdown. Allow room for JSON escaping on the wire.
const maximumAgentOutput = 6*(1<<20) + 128

type agentOutput struct {
	buffer   bytes.Buffer
	overflow bool
}

func (o *agentOutput) Write(p []byte) (int, error) {
	n := min(len(p), maximumAgentOutput-o.buffer.Len())
	o.buffer.Write(p[:n])
	if n != len(p) {
		o.overflow = true
	}
	return len(p), nil
}

type agentOutcome struct {
	Review   string `json:"review,omitempty"`
	Question string `json:"question,omitempty"`
}

func (o *agentOutput) outcome() (agentOutcome, error) {
	var outcome agentOutcome
	if o.overflow {
		return outcome, errors.New("agent output exceeded the result limit")
	}
	if err := json.Unmarshal(o.buffer.Bytes(), &outcome); err != nil {
		return outcome, fmt.Errorf("expected a JSON review or question from the local command: %w", err)
	}
	outcome.Review = strings.TrimSpace(outcome.Review)
	outcome.Question = strings.TrimSpace(outcome.Question)
	if (outcome.Review == "") == (outcome.Question == "") || len(outcome.Review)+len(outcome.Question) > 1<<20 {
		return outcome, errors.New("the local command must return exactly one non-empty review or question of at most 1 MiB")
	}
	return outcome, nil
}

func currentClaim(ctx context.Context, c *client.Client, taken api.Issue) (*api.Issue, error) {
	// The client permits long polls for new work. A check on a running
	// command needs its own, shorter bound when a connection goes quiet.
	ctx, cancel := context.WithTimeout(ctx, 10*time.Second)
	defer cancel()
	read, err := client.Checked(c.ReadIssueWithResponse(ctx, taken.Key))
	if err != nil {
		return nil, err
	}
	current := read.JSON200
	if current.Claim == nil || current.Claim.Holder.Id != taken.Claim.Holder.Id || !current.Claim.Since.Equal(taken.Claim.Since) {
		return nil, &client.Failure{Code: exit.Conflict, Message: "the original claim on " + taken.Key + " is no longer active"}
	}
	return current, nil
}

func atIssueVersion(issue *api.Issue) api.RequestEditorFn {
	return func(_ context.Context, r *http.Request) error {
		r.Header.Set("If-Match", `"`+issue.UpdatedAt.Format(time.RFC3339Nano)+`"`)
		return nil
	}
}

func handIn(ctx context.Context, log io.Writer, c *client.Client, taken api.Issue, outcome agentOutcome) error {
	current, err := currentClaim(ctx, c, taken)
	if err != nil {
		return err
	}
	if outcome.Review != "" {
		_, err = client.Checked(c.ReviewIssueWithResponse(ctx, taken.Key, api.ReviewRequest{Result: &outcome.Review}, atIssueVersion(current)))
		if err == nil {
			fmt.Fprintf(log, "%s is ready for review.\n", taken.Key)
		}
		return err
	}
	_, err = client.Checked(c.AskQuestionWithResponse(ctx, taken.Key, api.AskRequest{Question: &outcome.Question}))
	if err != nil {
		return err
	}
	fmt.Fprintf(log, "Question recorded on %s.\n", taken.Key)
	current, err = currentClaim(ctx, c, taken)
	if err != nil {
		return err
	}
	_, err = client.Checked(c.ReleaseIssueWithResponse(ctx, taken.Key, atIssueVersion(current)))
	return err
}
