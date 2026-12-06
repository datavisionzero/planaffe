package cmd

import (
	"fmt"
	"strings"

	"github.com/google/uuid"
	"github.com/spf13/cobra"

	"github.com/datavisionzero/planaffe/src/cli/internal/api"
	"github.com/datavisionzero/planaffe/src/cli/internal/client"
	"github.com/datavisionzero/planaffe/src/cli/internal/config"
	"github.com/datavisionzero/planaffe/src/cli/internal/render"
)

func newProjectGitLab(g *globals) *cobra.Command {
	group := &cobra.Command{Use: "gitlab", Short: "Manage the GitLab repositories reporting merge requests to a project."}
	group.AddCommand(&cobra.Command{
		Use: "list KEY", Short: "List connected repositories.", Args: cobra.ExactArgs(1),
		RunE: func(cmd *cobra.Command, args []string) error {
			_, c, err := g.load()
			if err != nil {
				return err
			}
			resp, err := client.Checked(c.ListGitLabConnectionsWithResponse(cmd.Context(), strings.ToUpper(args[0])))
			if err != nil {
				return err
			}
			if g.json {
				return render.JSON(cmd.OutOrStdout(), resp.JSON200)
			}
			for _, row := range *resp.JSON200 {
				fmt.Fprintf(cmd.OutOrStdout(), "%s\t%s\n", row.Id, row.Repository)
			}
			return nil
		},
	}, &cobra.Command{
		Use: "connect KEY REPOSITORY_URL", Short: "Connect a repository and show its webhook secret once.", Args: cobra.ExactArgs(2),
		RunE: func(cmd *cobra.Command, args []string) error {
			cfg, c, err := g.load()
			if err != nil {
				return err
			}
			resp, err := client.Checked(c.ConnectGitLabWithResponse(cmd.Context(), strings.ToUpper(args[0]), api.ConnectGitLabRequest{Repository: args[1]}))
			if err != nil {
				return err
			}
			if g.json {
				return render.JSON(cmd.OutOrStdout(), resp.JSON200)
			}
			row := resp.JSON200
			fmt.Fprintf(cmd.OutOrStdout(), "Webhook URL: %s/hooks/gitlab/%s\nSecret token: %s\nTrigger: Merge request events\n", strings.TrimRight(cfg.URL, "/"), row.Id, row.Secret)
			return nil
		},
	}, &cobra.Command{
		Use: "disconnect KEY CONNECTION_ID", Short: "Stop accepting events from a repository.", Args: cobra.ExactArgs(2),
		RunE: func(cmd *cobra.Command, args []string) error {
			id, err := uuid.Parse(args[1])
			if err != nil {
				return &config.UsageError{Message: "CONNECTION_ID is a UUID."}
			}
			_, c, err := g.load()
			if err != nil {
				return err
			}
			_, err = client.Checked(c.DisconnectGitLabWithResponse(cmd.Context(), strings.ToUpper(args[0]), id))
			if err != nil {
				return err
			}
			if g.json {
				return render.JSON(cmd.OutOrStdout(), map[string]any{"disconnected": id})
			}
			fmt.Fprintln(cmd.OutOrStdout(), "Disconnected", id)
			return nil
		},
	})
	return group
}
