package cmd

import (
	"fmt"

	"github.com/google/uuid"
	"github.com/spf13/cobra"

	"github.com/datavisionzero/planaffe/src/cli/internal/api"
	"github.com/datavisionzero/planaffe/src/cli/internal/client"
	"github.com/datavisionzero/planaffe/src/cli/internal/config"
)

func newInbox(g *globals) *cobra.Command {
	root := &cobra.Command{Use: "inbox", Short: "Your assignments and questions across projects."}
	var workspace, cursor string
	var limit int32
	list := &cobra.Command{Use: "list", Short: "List entries, newest first.", Args: cobra.NoArgs, RunE: func(cmd *cobra.Command, args []string) error {
		params := &api.ListInboxParams{Project: optional(g.project), Cursor: optional(cursor), Limit: &limit}
		if workspace != "" {
			id, err := uuid.Parse(workspace)
			if err != nil {
				return &config.UsageError{Message: "--workspace expects a workspace ID."}
			}
			params.Workspace = &id
		}
		_, c, err := g.load()
		if err != nil {
			return err
		}
		resp, err := client.Checked(c.ListInboxWithResponse(cmd.Context(), params))
		if err != nil {
			return err
		}
		page := resp.JSON200
		if g.json {
			return renderJSON(cmd, page)
		}
		for _, item := range page.Items {
			event := "assignment"
			if item.QuestionId != nil {
				event = "question"
				if item.Answered {
					event = "answered"
				}
			}
			state := "unread"
			if item.Read {
				state = "read"
			}
			fmt.Fprintf(cmd.OutOrStdout(), "%s\t%s-%d\t%s\t%s\t%s\n", item.Id, item.Project, item.IssueNumber, event, state, item.Title)
		}
		if page.NextCursor != nil {
			fmt.Fprintf(cmd.ErrOrStderr(), "Next page: --cursor %s\n", *page.NextCursor)
		}
		return nil
	}}
	list.Flags().StringVar(&workspace, "workspace", "", "only projects in this workspace ID")
	list.Flags().StringVar(&cursor, "cursor", "", "the cursor returned by the previous page")
	list.Flags().Int32Var(&limit, "limit", 50, "number of entries, from 1 to 200")
	read := &cobra.Command{Use: "read ID", Short: "Mark an inbox entry as read.", Args: cobra.ExactArgs(1), RunE: func(cmd *cobra.Command, args []string) error {
		id, err := uuid.Parse(args[0])
		if err != nil {
			return &config.UsageError{Message: "ID must be an inbox entry ID from pa inbox list."}
		}
		_, c, err := g.load()
		if err != nil {
			return err
		}
		if _, err := client.Checked(c.ReadInboxEntryWithResponse(cmd.Context(), id)); err != nil {
			return err
		}
		if g.json {
			return renderJSON(cmd, map[string]any{"id": id, "read": true})
		}
		fmt.Fprintln(cmd.OutOrStdout(), "Marked as read.")
		return nil
	}}
	root.AddCommand(list, read)
	return root
}
