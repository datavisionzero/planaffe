package cmd

import (
	"bytes"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"math"
)

var driverCommands = map[string][]string{
	"codex":       {"codex", "exec", "--sandbox", "workspace-write", "--json", "-"},
	"claude":      {"claude", "-p", "--output-format", "json"},
	"antigravity": {"agy", "--input-format", "stream-json", "--output-format", "stream-json"},
	"opencode":    {"opencode", "run", "--format", "json"},
}

func driverPrompt(driver string, prompt *bytes.Buffer) io.Reader {
	if driver != "antigravity" {
		return prompt
	}
	var stream bytes.Buffer
	_ = json.NewEncoder(&stream).Encode(map[string]any{"event": "user", "message": map[string]string{"content": prompt.String()}})
	return &stream
}

// Drain event streams as the child writes them. Keep only the final message,
// counters and one bounded event; tool transcripts never leave the machine.
type driverOutput struct {
	driver       string
	line         agentOutput
	answer       string
	tokens       *int64
	err          error
	openStep     bool
	missingUsage bool
}

func (d *driverOutput) Write(p []byte) (int, error) {
	if d.driver == "custom" || d.driver == "claude" {
		return d.line.Write(p)
	}
	size := len(p)
	for len(p) > 0 {
		before, after, end := bytes.Cut(p, []byte{'\n'})
		_, _ = d.line.Write(before)
		if end {
			d.consume()
		}
		p = after
	}
	return size, nil
}

func (d *driverOutput) consume() {
	raw := bytes.TrimSpace(d.line.buffer.Bytes())
	defer func() { d.line.buffer.Reset(); d.line.overflow = false }()
	if d.line.overflow {
		d.err = errors.New("agent event exceeds the result limit")
		return
	}
	if len(raw) == 0 {
		return
	}
	var e struct {
		Type, Event string
		Item        struct{ Type, Text string }
		Part        struct {
			Text   string
			Tokens map[string]json.RawMessage
		}
		Result  json.RawMessage
		Usage   map[string]json.RawMessage
		IsError bool `json:"is_error"`
	}
	if json.Unmarshal(raw, &e) != nil {
		d.err = errors.New("invalid agent event")
		return
	}
	switch d.driver {
	case "codex":
		switch e.Type {
		case "item.completed":
			if e.Item.Type == "agent_message" {
				d.answer = e.Item.Text
			}
		case "turn.completed":
			d.readUsage(e.Usage, "input_tokens", "output_tokens")
		case "turn.failed", "error":
			d.err = errors.New("Codex reported a failed turn")
		}
	case "claude":
		if e.Type != "result" || e.IsError {
			d.err = errors.New("Claude Code reported an unsuccessful result")
		}
		if json.Unmarshal(e.Result, &d.answer) != nil {
			d.err = errors.New("Claude Code result has no answer")
		}
		d.readUsage(e.Usage, "input_tokens", "output_tokens", "cache_creation_input_tokens", "cache_read_input_tokens")
	case "antigravity":
		if e.Event != "result" {
			return
		}
		var result struct {
			Response, Status string
			Usage            map[string]json.RawMessage
		}
		if json.Unmarshal(e.Result, &result) != nil || result.Status != "SUCCESS" {
			d.err = errors.New("Antigravity reported an unsuccessful result")
		}
		d.answer = result.Response
		d.readUsage(result.Usage, "total_tokens")
	case "opencode":
		switch e.Type {
		case "step_start":
			d.openStep = true
		case "text":
			d.answer = e.Part.Text
		case "error":
			d.err = errors.New("OpenCode reported an error")
		case "step_finish":
			d.openStep = false
			var usage struct {
				Total         *int64
				Input, Output *int64
				Reasoning     int64
				Cache         struct{ Read, Write int64 }
			}
			rawTokens, _ := json.Marshal(e.Part.Tokens)
			if json.Unmarshal(rawTokens, &usage) != nil {
				d.missingUsage = true
				return
			}
			if usage.Total != nil {
				d.addUsage(map[string]int64{"total": *usage.Total}, "total")
				return
			}
			if usage.Input == nil || usage.Output == nil {
				d.missingUsage = true
				return
			}
			d.addUsage(map[string]int64{"input": *usage.Input, "output": *usage.Output, "reasoning": usage.Reasoning, "read": usage.Cache.Read, "write": usage.Cache.Write}, "input", "output", "reasoning", "read", "write")
		}
	}
}

func (d *driverOutput) readUsage(raw map[string]json.RawMessage, keys ...string) {
	counts := map[string]int64{}
	for _, key := range keys {
		if value, ok := raw[key]; ok {
			var n *int64
			if json.Unmarshal(value, &n) != nil || n == nil {
				d.missingUsage = true
				return
			}
			counts[key] = *n
		}
	}
	d.addUsage(counts, keys...)
}

func (d *driverOutput) addUsage(usage map[string]int64, keys ...string) {
	if _, ok := usage[keys[0]]; !ok {
		d.missingUsage = true
		return
	}
	if len(keys) > 1 {
		if _, ok := usage[keys[1]]; !ok {
			d.missingUsage = true
			return
		}
	}
	if d.tokens == nil {
		d.tokens = new(int64)
	}
	for _, key := range keys {
		n := usage[key]
		if n < 0 || n > math.MaxInt64-*d.tokens {
			d.missingUsage = true
			return
		}
		*d.tokens += n
	}
}

func (d *driverOutput) finish() (agentOutcome, *int64, error) {
	if d.driver == "custom" {
		out, err := d.line.outcome()
		return out, nil, err
	}
	d.consume()
	if d.openStep || d.missingUsage {
		d.tokens = nil
	}
	if d.err != nil {
		return agentOutcome{}, d.tokens, fmt.Errorf("%s: %w", d.driver, d.err)
	}
	var response agentOutput
	_, _ = response.Write([]byte(d.answer))
	out, err := response.outcome()
	return out, d.tokens, err
}
