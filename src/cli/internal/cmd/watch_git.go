package cmd

import (
	"context"
	"crypto/sha256"
	"errors"
	"fmt"
	"os"
	"os/exec"
	"path/filepath"
	"strings"
	"time"
)

func runnerGit(ctx context.Context, dir string, args ...string) (string, error) {
	child := exec.CommandContext(ctx, "git", args...)
	child.Dir = dir
	child.Env = append(child.Environ(), "GIT_TERMINAL_PROMPT=0", "GIT_ALLOW_PROTOCOL=file:https:ssh")
	configureRunnerProcess(child)
	child.WaitDelay = 2 * time.Second
	output, err := child.CombinedOutput()
	if err != nil {
		return "", fmt.Errorf("git %s: %w: %s", args[0], err, strings.TrimSpace(string(output)))
	}
	return strings.TrimSpace(string(output)), nil
}

func hasBranch(ctx context.Context, cache, ref string) (bool, error) {
	_, err := runnerGit(ctx, cache, "show-ref", "--verify", "--quiet", ref)
	var status *exec.ExitError
	if errors.As(err, &status) && status.ExitCode() == 1 {
		return false, nil
	}
	return err == nil, err
}

func (r watchRepository) checkout(ctx context.Context, root, key string) (string, error) {
	if !issueKeyPattern.MatchString(key) || !strings.HasPrefix(key, r.project+"-") {
		return "", fmt.Errorf("invalid issue key for %s", r.project)
	}
	sum := sha256.Sum256([]byte(r.url))
	cache := filepath.Join(root, "repositories", fmt.Sprintf("%x", sum[:16]))
	tree := filepath.Join(root, "issues", key)
	branch := "agent/" + key
	if _, err := os.Stat(cache); os.IsNotExist(err) {
		if err := os.MkdirAll(filepath.Dir(cache), 0700); err != nil {
			return "", err
		}
		tmp, err := os.MkdirTemp(filepath.Dir(cache), ".clone-")
		if err != nil {
			return "", err
		}
		defer os.RemoveAll(tmp)
		if _, err := runnerGit(ctx, root, "clone", "--no-checkout", "--no-local", "--", r.url, tmp); err != nil {
			return "", err
		}
		if err := os.Rename(tmp, cache); err != nil {
			return "", err
		}
	} else if err != nil {
		return "", err
	}
	origin, err := runnerGit(ctx, cache, "config", "--get", "remote.origin.url")
	if err != nil {
		return "", err
	}
	if origin != r.url && !(filepath.IsAbs(r.url) && filepath.Clean(origin) == filepath.Clean(r.url)) {
		return "", fmt.Errorf("origin in %s differs from runner configuration", cache)
	}
	if _, err := os.Lstat(tree); err == nil {
		common, err := runnerGit(ctx, tree, "rev-parse", "--path-format=absolute", "--git-common-dir")
		if err != nil {
			return "", err
		}
		expected, err := os.Stat(filepath.Join(cache, ".git"))
		if err != nil {
			return "", err
		}
		actual, err := os.Stat(common)
		if err != nil || !os.SameFile(expected, actual) {
			return "", fmt.Errorf("%s belongs to a different repository", tree)
		}
		head, err := runnerGit(ctx, tree, "symbolic-ref", "HEAD")
		if err != nil || head != "refs/heads/"+branch {
			return "", fmt.Errorf("expected branch %s in %s; inspect the worktree", branch, tree)
		}
		return tree, nil
	} else if !os.IsNotExist(err) {
		return "", err
	}
	base := "HEAD"
	if r.base != "" {
		base = "refs/heads/" + r.base
	}
	if _, err := runnerGit(ctx, cache, "fetch", "--atomic", "--prune", "--no-tags", "origin", "+"+base+":refs/planaffe/base", "+refs/heads/*:refs/remotes/origin/*"); err != nil {
		return "", err
	}
	if err := os.MkdirAll(filepath.Dir(tree), 0700); err != nil {
		return "", err
	}
	local, err := hasBranch(ctx, cache, "refs/heads/"+branch)
	if err != nil {
		return "", err
	}
	args := []string{"worktree", "add"}
	if local {
		args = append(args, tree, branch)
	} else {
		ref := "refs/planaffe/base"
		remote := "refs/remotes/origin/" + branch
		exists, err := hasBranch(ctx, cache, remote)
		if err != nil {
			return "", err
		}
		if exists {
			ref = remote
		}
		args = append(args, "--no-track", "-b", branch, tree, ref)
	}
	_, err = runnerGit(ctx, cache, args...)
	return tree, err
}
