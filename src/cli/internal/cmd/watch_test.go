package cmd

import (
	"context"
	"encoding/json"
	"fmt"
	"io"
	"net/http"
	"net/http/httptest"
	"os"
	"path/filepath"
	"strings"
	"testing"
	"time"

	"github.com/datavisionzero/planaffe/src/cli/internal/exit"
)

// Invoke this test binary as the local coding CLI on every supported OS.
func TestWatchChild(t *testing.T) {
	if os.Getenv("PLANAFFE_WATCH_TEST_CHILD") != "1" {
		return
	}
	prompt, err := io.ReadAll(os.Stdin)
	if err != nil || !strings.Contains(string(prompt), "The plan.") || os.Getenv("PLANAFFE_ISSUE") != "PLAN-42" {
		os.Exit(3)
	}
	if _, err := os.Stat(".planaffe"); err != nil {
		os.Exit(4)
	}
	switch os.Args[len(os.Args)-1] {
	case "review":
		fmt.Print(`{"review":"Implemented and checked."}`)
	case "question":
		fmt.Print(`{"question":"Which format?"}`)
	case "invalid":
		fmt.Print("Logs instead of a result.")
	case "crash":
		os.Exit(5)
	case "wait":
		time.Sleep(time.Minute)
	default:
		os.Exit(6)
	}
	os.Exit(0)
}

func TestManagedWatchStartsInIssueWorktreeAndResumes(t *testing.T) {
	t.Setenv("PLANAFFE_WATCH_TEST_CHILD", "1")
	remote := repository(t, "project = PLAN\n")
	git := func(dir string, args ...string) string {
		t.Helper()
		out, err := runnerGit(t.Context(), dir, args...)
		if err != nil {
			t.Fatal(err)
		}
		return out
	}
	git(remote, "init", "-b", "trunk")
	git(remote, "add", ".planaffe")
	git(remote, "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "-m", "Initial")
	git(remote, "checkout", "-b", "integration")
	git(remote, "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "commit", "--allow-empty", "-m", "Integration")
	base := git(remote, "rev-parse", "HEAD")
	git(remote, "checkout", "trunk")
	launcher := repository(t, "invalid project file")
	path := filepath.Join(launcher, "runner.toml")
	settings := "directory = 'state'\n[[repository]]\nproject='EMPTY'\nurl='unused'\n[[repository]]\nproject='PLAN'\nrepo='repo/api'\nbase='integration'\nurl='" + filepath.ToSlash(remote) + "'\n"
	if err := os.WriteFile(path, []byte(settings), 0600); err != nil {
		t.Fatal(err)
	}
	active := strings.Replace(issue, "2026-09-02T18:03:07.123456Z", time.Now().Add(time.Hour).UTC().Format(time.RFC3339Nano), 1)
	var projects []string
	f := &fake{t: t, version: "0.0.0-dev", answer: func(r *http.Request) (int, string) {
		switch r.URL.Path {
		case "/me":
			return 200, `{"kind":"agent","id":"0198e0c0-0000-7000-8000-000000000001"}`
		case "/projects/EMPTY/next":
			projects = append(projects, "EMPTY")
			return 200, `{"issue":null}`
		case "/projects/PLAN/next":
			projects = append(projects, "PLAN")
			return 200, `{"issue":` + active + `}`
		case "/issues/PLAN-42", "/issues/PLAN-42/review", "/issues/PLAN-42/release":
			return 200, active
		case "/issues/PLAN-42/questions":
			return 201, `{}`
		default:
			return 404, `{}`
		}
	}}
	server := httptest.NewServer(f.handler())
	defer server.Close()
	executable, err := os.Executable()
	if err != nil {
		t.Fatal(err)
	}
	start := func(mode string) {
		t.Helper()
		code, _, log := run(t, server, launcher, "watch", "--config", path, "--once", "--", executable, "-test.run=^TestWatchChild$", "--", mode)
		if code != exit.OK {
			t.Fatalf("exit %d: %s", code, log)
		}
	}
	start("question")
	trees, _ := filepath.Glob(filepath.Join(launcher, "state", "*", "issues", "PLAN-42"))
	if len(trees) != 1 {
		t.Fatalf("expected one issue worktree: %v", trees)
	}
	tree := trees[0]
	if git(tree, "branch", "--show-current") != "agent/PLAN-42" || git(tree, "rev-parse", "HEAD") != base {
		t.Fatal("wrong issue branch or base")
	}
	if err := os.WriteFile(filepath.Join(tree, "draft"), []byte("partial"), 0600); err != nil {
		t.Fatal(err)
	}
	start("review")
	draft, err := os.ReadFile(filepath.Join(tree, "draft"))
	if err != nil || string(draft) != "partial" || strings.Join(projects, ",") != "EMPTY,PLAN,EMPTY,PLAN" {
		t.Fatal("failed to resume across project scan", projects, err)
	}
	if !strings.Contains(f.bodies[2], `"label":["repo/api"]`) || !strings.Contains(f.bodies[2], `"repo":"repo/api"`) || !strings.Contains(f.bodies[2], `"wait":null`) {
		t.Fatalf("unexpected selection %s", f.bodies[2])
	}
	// A second issue gets today's remote HEAD and its own clean checkout.
	root := filepath.Dir(filepath.Dir(tree))
	r := watchRepository{project: "PLAN", url: filepath.ToSlash(remote)}
	other, err := r.checkout(t.Context(), root, "PLAN-43")
	if err != nil || git(other, "rev-parse", "HEAD") != git(remote, "rev-parse", "HEAD") {
		t.Fatal("remote default branch", err)
	}
	if _, err := os.Stat(filepath.Join(other, "draft")); !os.IsNotExist(err) {
		t.Fatal("draft leaked into another worktree")
	}
	// A published issue branch takes precedence on a fresh machine.
	git(tree, "push", "origin", "HEAD:refs/heads/agent/PLAN-44")
	fresh, err := r.checkout(t.Context(), t.TempDir(), "PLAN-44")
	if err != nil || git(fresh, "rev-parse", "HEAD") != base {
		t.Fatal("remote issue branch", err)
	}
}

func TestManagedWatchRejectsAmbiguousMapping(t *testing.T) {
	path := filepath.Join(t.TempDir(), "runner.toml")
	for _, mapping := range []string{"repo='repo/api'", "repo='repo/web'\ndefault=true", ""} {
		content := "directory='state'\n[[repository]]\nproject='PLAN'\nurl='one'\nrepo='repo/api'\ndefault=true\n[[repository]]\nproject='PLAN'\nurl='two'\n" + mapping
		if err := os.WriteFile(path, []byte(content), 0600); err != nil {
			t.Fatal(err)
		}
		if _, _, err := readWatchConfig(path); err == nil {
			t.Fatal("accepted ambiguous mapping", mapping)
		}
	}
	request := (watchRepository{repo: "repo/api", fallback: true}).selection([]string{"ready-to-code"}, nil)
	if *request.Repo != "repo/api" || strings.Join(*request.Label, ",") != "ready-to-code" {
		t.Fatal("default mapping should accept unlabeled issues")
	}
}

func TestWatchHandsOneClaimToALocalProcess(t *testing.T) {
	for _, mode := range []string{"review", "question", "invalid", "crash", "lost", "expired", "empty", "user"} {
		t.Run(mode, func(t *testing.T) {
			t.Setenv("PLANAFFE_WATCH_TEST_CHILD", "1")
			deadline := time.Now().Add(time.Hour)
			if mode == "expired" {
				deadline = time.Now().Add(2 * time.Second)
			}
			active := strings.Replace(issue, "2026-09-02T18:03:07.123456Z", deadline.UTC().Format(time.RFC3339Nano), 1)
			calls := []string{}
			f := &fake{t: t, version: "0.0.0-dev", answer: func(r *http.Request) (int, string) {
				calls = append(calls, r.Method+" "+r.URL.Path)
				switch r.URL.Path {
				case "/me":
					kind := "agent"
					if mode == "user" {
						kind = "user"
					}
					return 200, `{"kind":"` + kind + `","id":"0198e0c0-0000-7000-8000-000000000001"}`
				case "/projects/PLAN/next":
					if mode == "empty" {
						return 200, `{"issue":null}`
					}
					return 200, `{"issue":` + active + `}`
				case "/issues/PLAN-42":
					if mode == "lost" {
						// Even a new claim by this same identity is a different run.
						return 200, strings.Replace(active, `"since":"2026-09-02`, `"since":"2026-09-03`, 1)
					}
					return 200, active
				case "/issues/PLAN-42/questions":
					return 201, `{}`
				case "/issues/PLAN-42/review", "/issues/PLAN-42/release":
					if r.Header.Get("If-Match") != `"2026-09-02T14:03:07.123456Z"` {
						t.Error("missing issue version")
					}
					return 200, active
				}
				return 404, `{}`
			}}
			server := httptest.NewServer(f.handler())
			defer server.Close()
			childMode := mode
			switch mode {
			case "lost":
				childMode = "review"
			case "expired":
				childMode = "wait"
			}
			executable, err := os.Executable()
			if err != nil {
				t.Fatal(err)
			}
			code, output, log := run(t, server, repository(t, "project = PLAN\nrepo = repo/api\n"),
				"watch", "--once", "--label", "build", "--", executable, "-test.run=^TestWatchChild$", "--", childMode)
			expectedCalls := []string{"GET /me"}
			expectedCode := exit.OK
			if mode != "user" {
				expectedCalls = append(expectedCalls, "POST /projects/PLAN/next")
				var selection struct {
					Ready bool
					Repo  string
					Label []string
				}
				if len(f.bodies) < 2 || json.Unmarshal([]byte(f.bodies[1]), &selection) != nil || !selection.Ready || selection.Repo != "repo/api" || strings.Join(selection.Label, ",") != "build" {
					t.Fatalf("unexpected selection %v", f.bodies)
				}
			}
			switch mode {
			case "review":
				expectedCalls = append(expectedCalls, "GET /issues/PLAN-42", "POST /issues/PLAN-42/review")
				if !strings.Contains(output, "Implemented and checked.") || !strings.Contains(f.bodies[len(f.bodies)-1], `"result":"Implemented and checked."`) {
					t.Errorf("missing result: %s, %v", output, f.bodies)
				}
			case "question":
				expectedCalls = append(expectedCalls, "GET /issues/PLAN-42", "POST /issues/PLAN-42/questions", "GET /issues/PLAN-42", "POST /issues/PLAN-42/release")
			case "lost":
				expectedCode = exit.Conflict
				expectedCalls = append(expectedCalls, "GET /issues/PLAN-42")
			case "invalid", "crash", "expired":
				expectedCode = exit.Unexpected
			case "empty":
				expectedCode = exit.Empty
			case "user":
				expectedCode = exit.Denied
			}
			if code != expectedCode || strings.Join(calls, ",") != strings.Join(expectedCalls, ",") {
				t.Fatalf("exit %d, calls %v, stderr %s", code, calls, log)
			}
		})
	}
}

func TestWatchCancellationDuringEmptyWait(t *testing.T) {
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		w.Header().Set("Content-Type", "application/json")
		if r.URL.Path == "/me" {
			fmt.Fprint(w, `{"kind":"agent"}`)
			return
		}
		_, _ = io.Copy(io.Discard, r.Body)
		cancel()
		<-r.Context().Done()
	}))
	defer server.Close()
	executable, err := os.Executable()
	if err != nil {
		t.Fatal(err)
	}
	code := Run(ctx, []string{"watch", "--", executable}, Env{
		Dir: repository(t, "project = PLAN\n"), Settings: t.TempDir() + "/config", Stdout: io.Discard, Stderr: io.Discard,
		Getenv: func(k string) string {
			return map[string]string{"PLANAFFE_URL": server.URL, "PLANAFFE_TOKEN": "test"}[k]
		},
	})
	if code != exit.Interrupted {
		t.Fatalf("exit %d", code)
	}
}
