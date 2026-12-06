package cmd

import (
	"bufio"
	"fmt"
	"os"
	"path/filepath"
	"regexp"
	"strconv"
	"strings"

	"github.com/datavisionzero/planaffe/src/cli/internal/api"
)

type watchRepository struct {
	project, repo, url, base string
	fallback                 bool
}

func (r watchRepository) selection(labels []string, wait *int32) api.NextRequest {
	ready := true
	request := api.NextRequest{Ready: &ready, Wait: wait, Repo: optional(r.repo)}
	if r.repo != "" && !r.fallback {
		labels = append(append([]string{}, labels...), r.repo)
	}
	if len(labels) != 0 {
		request.Label = &labels
	}
	return request
}

var projectKeyPattern = regexp.MustCompile(`^[A-Z][A-Z0-9]{1,9}$`)
var issueKeyPattern = regexp.MustCompile(`^[A-Z][A-Z0-9]{1,9}-[1-9][0-9]*$`)

// Runner configuration uses a small TOML subset: single-line strings,
// booleans and an array of repository tables. Reject unsupported syntax.
var watchSetting = regexp.MustCompile(`^([a-z_]+)\s*=\s*("(?:[^"\\]|\\["\\])*"|'[^']*'|true|false)\s*(?:#.*)?$`)

func readWatchConfig(path string) (string, []watchRepository, error) {
	f, err := os.Open(path)
	if err != nil {
		return "", nil, err
	}
	defer f.Close()
	root := ""
	var repositories []watchRepository
	seen := map[string]bool{}
	s := bufio.NewScanner(f)
	for line := 1; s.Scan(); line++ {
		raw := strings.TrimSpace(s.Text())
		if raw == "" || strings.HasPrefix(raw, "#") {
			continue
		}
		if header, _, _ := strings.Cut(raw, "#"); strings.TrimSpace(header) == "[[repository]]" {
			repositories = append(repositories, watchRepository{})
			seen = map[string]bool{}
			continue
		}
		m := watchSetting.FindStringSubmatch(raw)
		if m == nil || seen[m[1]] {
			return "", nil, fmt.Errorf("%s:%d: invalid or repeated runner setting", path, line)
		}
		key, value := m[1], m[2]
		seen[key] = true
		quoted := value[0] == '"' || value[0] == '\''
		if (key == "default") == quoted {
			return "", nil, fmt.Errorf("%s:%d: expected a quoted string or a boolean for default", path, line)
		}
		if quoted {
			if value[0] == '"' {
				value, err = strconv.Unquote(value)
				if err != nil {
					return "", nil, err
				}
			} else {
				value = value[1 : len(value)-1]
			}
			if strings.TrimSpace(value) == "" {
				return "", nil, fmt.Errorf("%s:%d: empty %s", path, line, key)
			}
		}
		if len(repositories) == 0 && key == "directory" {
			root = value
			continue
		}
		if len(repositories) == 0 {
			return "", nil, fmt.Errorf("%s:%d: expected [[repository]]", path, line)
		}
		r := &repositories[len(repositories)-1]
		switch key {
		case "project":
			r.project = value
		case "url":
			r.url = value
		case "base":
			r.base = value
		case "repo":
			r.repo = value
		case "default":
			r.fallback = value == "true"
		default:
			return "", nil, fmt.Errorf("%s:%d: unknown repository setting %q", path, line, key)
		}
	}
	if err := s.Err(); err != nil {
		return "", nil, err
	}
	if root == "" || len(repositories) == 0 {
		return "", nil, fmt.Errorf("%s needs a directory and at least one [[repository]]", path)
	}
	mappings := map[string]map[string]bool{}
	defaults := map[string]bool{}
	for i := range repositories {
		r := &repositories[i]
		if !projectKeyPattern.MatchString(r.project) || r.url == "" || strings.HasPrefix(r.url, "-") {
			return "", nil, fmt.Errorf("%s: each repository needs a valid project key and Git URL", path)
		}
		// Git records a local clone's absolute source as its origin.
		if filepath.IsAbs(r.url) || !strings.Contains(r.url, ":") {
			if !filepath.IsAbs(r.url) {
				r.url = filepath.Join(filepath.Dir(path), r.url)
			}
			r.url = filepath.ToSlash(filepath.Clean(r.url))
		}
		labels := mappings[r.project]
		if labels == nil {
			labels = map[string]bool{}
			mappings[r.project] = labels
		}
		if labels[r.repo] || labels[""] || (r.repo == "" && len(labels) > 0) || (r.fallback && defaults[r.project]) {
			return "", nil, fmt.Errorf("%s: ambiguous repository mapping for %s; use distinct repo labels and at most one default", path, r.project)
		}
		labels[r.repo] = true
		if r.fallback {
			defaults[r.project] = true
		}
	}
	if !filepath.IsAbs(root) {
		root = filepath.Join(filepath.Dir(path), root)
	}
	root, err = filepath.Abs(root)
	return root, repositories, err
}
