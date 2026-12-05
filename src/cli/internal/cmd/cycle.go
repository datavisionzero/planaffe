package cmd

import (
	"fmt"
	"io"
	"time"

	"github.com/google/uuid"
	"github.com/oapi-codegen/runtime/types"
	"github.com/spf13/cobra"

	"github.com/datavisionzero/planaffe/src/cli/internal/api"
	"github.com/datavisionzero/planaffe/src/cli/internal/client"
	"github.com/datavisionzero/planaffe/src/cli/internal/config"
	"github.com/datavisionzero/planaffe/src/cli/internal/render"
)

func cycleID(value string) (*uuid.UUID, error) {
	id, err := uuid.Parse(value)
	if err != nil {
		return nil, &config.UsageError{Message: "Enter the cycle ID shown by pa cycle list."}
	}
	return &id, nil
}

func cycleLine(out io.Writer, cycle api.Cycle) {
	fmt.Fprintf(out, "%s\t%s\t%s\t%s – %s", cycle.Id, cycle.Name, cycle.Status, cycle.StartDate, cycle.EndDate)
	if cycle.EndDateReached {
		fmt.Fprint(out, "\tEnd date reached")
	}
	fmt.Fprintln(out)
}

func newCycle(g *globals) *cobra.Command {
	root := &cobra.Command{Use: "cycle", Short: "Plan project periods and inspect their issues and history."}
	type operation func(*cobra.Command, []string, string, *client.Client) error
	command := func(use, short string, args cobra.PositionalArgs, operation operation) *cobra.Command {
		sub := &cobra.Command{Use: use, Short: short, Args: args, RunE: func(cmd *cobra.Command, args []string) error {
			cfg, c, err := g.load()
			if err != nil {
				return err
			}
			key, err := requireProject(cfg)
			if err != nil {
				return err
			}
			return operation(cmd, args, key, c)
		}}
		root.AddCommand(sub)
		return sub
	}

	command("list", "Show planned, active and finished cycles.", cobra.NoArgs, func(cmd *cobra.Command, _ []string, key string, c *client.Client) error {
		r, err := client.Checked(c.ListCyclesWithResponse(cmd.Context(), key))
		if err != nil {
			return err
		}
		if g.json {
			return render.JSON(cmd.OutOrStdout(), r.JSON200)
		}
		for _, cycle := range *r.JSON200 {
			cycleLine(cmd.OutOrStdout(), cycle)
		}
		return nil
	})
	command("view ID", "Read the period, counts and issues.", cobra.ExactArgs(1), func(cmd *cobra.Command, args []string, key string, c *client.Client) error {
		id, err := cycleID(args[0])
		if err != nil {
			return err
		}
		r, err := client.Checked(c.ReadCycleWithResponse(cmd.Context(), key, *id))
		if err != nil {
			return err
		}
		if g.json {
			return render.JSON(cmd.OutOrStdout(), r.JSON200)
		}
		detail := r.JSON200
		out := cmd.OutOrStdout()
		cycleLine(out, detail.Cycle)
		if detail.Cycle.StartedBy != nil {
			fmt.Fprintf(out, "Started by %s\n", detail.Cycle.StartedBy.Name)
		}
		if detail.Cycle.FinishedBy != nil {
			fmt.Fprintf(out, "Finished by %s\n", detail.Cycle.FinishedBy.Name)
		}
		fmt.Fprintf(out, "%d open · %d done · %d canceled\n", detail.Open, detail.Done, detail.Canceled)
		for _, issue := range detail.Issues {
			if issue.Key == nil || issue.Title == nil {
				fmt.Fprintf(out, "Unavailable issue\t%s\n", issue.Status)
				continue
			}
			fmt.Fprintf(out, "%s\t%s\t%s\n", *issue.Key, issue.Status, *issue.Title)
		}
		return nil
	})
	command("create NAME START-DATE END-DATE", "Create a planned cycle with inclusive YYYY-MM-DD dates.", cobra.ExactArgs(3), func(cmd *cobra.Command, args []string, key string, c *client.Client) error {
		start, err := time.Parse(time.DateOnly, args[1])
		if err != nil {
			return &config.UsageError{Message: "Start date must be YYYY-MM-DD."}
		}
		end, err := time.Parse(time.DateOnly, args[2])
		if err != nil {
			return &config.UsageError{Message: "End date must be YYYY-MM-DD."}
		}
		r, err := client.Checked(c.CreateCycleWithResponse(cmd.Context(), key, api.CreateCycleRequest{Name: args[0], StartDate: types.Date{Time: start}, EndDate: types.Date{Time: end}}))
		if err != nil {
			return err
		}
		if g.json {
			return render.JSON(cmd.OutOrStdout(), r.JSON201)
		}
		cycleLine(cmd.OutOrStdout(), *r.JSON201)
		return nil
	})
	command("start ID", "Start a planned cycle.", cobra.ExactArgs(1), func(cmd *cobra.Command, args []string, key string, c *client.Client) error {
		id, err := cycleID(args[0])
		if err != nil {
			return err
		}
		_, err = client.Checked(c.StartCycleWithResponse(cmd.Context(), key, *id))
		if err != nil {
			return err
		}
		if g.json {
			return render.JSON(cmd.OutOrStdout(), map[string]any{"cycle": id, "started": true})
		}
		fmt.Fprintln(cmd.OutOrStdout(), "Cycle started.")
		return nil
	})
	command("assign ID|none ISSUE...", "Assign the selected issues to a cycle or unplan them.", cobra.MinimumNArgs(2), func(cmd *cobra.Command, args []string, key string, c *client.Client) error {
		var id *uuid.UUID
		if args[0] != "none" {
			var err error
			id, err = cycleID(args[0])
			if err != nil {
				return err
			}
		}
		_, err := client.Checked(c.AssignCycleWithResponse(cmd.Context(), key, api.AssignCycleRequest{Cycle: id, Issues: args[1:]}))
		if err != nil {
			return err
		}
		if g.json {
			return render.JSON(cmd.OutOrStdout(), map[string]any{"cycle": id, "issues": args[1:]})
		}
		fmt.Fprintf(cmd.OutOrStdout(), "Updated %d issue(s).\n", len(args)-1)
		return nil
	})
	var next string
	var carry, unplan []string
	var startNext bool
	finish := command("finish ID", "Finish the active cycle, explicitly carrying or unplanning each unfinished issue.", cobra.ExactArgs(1), func(cmd *cobra.Command, args []string, key string, c *client.Client) error {
		id, err := cycleID(args[0])
		if err != nil {
			return err
		}
		body := api.FinishCycleRequest{StartSuccessor: startNext, Carry: append([]string{}, carry...), Unplan: append([]string{}, unplan...)}
		if next != "" {
			body.Successor, err = cycleID(next)
			if err != nil {
				return err
			}
		}
		_, err = client.Checked(c.FinishCycleWithResponse(cmd.Context(), key, *id, body))
		if err != nil {
			return err
		}
		if g.json {
			return render.JSON(cmd.OutOrStdout(), map[string]any{"cycle": id, "finished": true})
		}
		fmt.Fprintln(cmd.OutOrStdout(), "Cycle finished.")
		return nil
	})
	finish.Flags().StringVar(&next, "successor", "", "planned cycle to receive work or start")
	finish.Flags().BoolVar(&startNext, "start-successor", false, "start the successor in the same act")
	finish.Flags().StringArrayVar(&carry, "carry", nil, "unfinished issue to carry to the successor; repeatable")
	finish.Flags().StringArrayVar(&unplan, "unplan", nil, "unfinished issue to leave unplanned; repeatable")
	return root
}
