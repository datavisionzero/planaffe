package cmd

import "testing"

func TestDriverOutputUsesReportedUsageAndFinalAnswer(t *testing.T) {
	for _, tc := range []struct {
		driver, events string
		tokens         int64
	}{
		{"codex", `{"type":"item.completed","item":{"type":"agent_message","text":"{\"review\":\"done\"}"}}
{"type":"turn.completed","usage":{"input_tokens":10,"cached_input_tokens":6,"output_tokens":5}}`, 15},
		{"claude", `{"type":"result","result":"{\"review\":\"done\"}","usage":{"input_tokens":10,"output_tokens":5,"cache_creation_input_tokens":3,"cache_read_input_tokens":2,"cache_creation":{"ephemeral_5m_input_tokens":3},"service_tier":"standard"}}`, 20},
		{"antigravity", `{"event":"step_update","step_update":{"usage":{"total_tokens":99}}}
{"event":"result","result":{"status":"SUCCESS","response":"{\"review\":\"done\"}","usage":{"total_tokens":12}}}`, 12},
		{"opencode", `{"type":"step_finish","part":{"tokens":{"total":8}}}
{"type":"text","part":{"text":"{\"review\":\"done\"}"}}
{"type":"step_finish","part":{"tokens":{"input":4,"output":2,"cache":{"read":1}}}}`, 15},
		{"opencode", `{"type":"step_finish","part":{"tokens":{"total":8}}}
{"type":"step_start"}
{"type":"text","part":{"text":"{\"review\":\"done\"}"}}`, -1},
	} {
		d := driverOutput{driver: tc.driver}
		for _, c := range []byte(tc.events) {
			_, _ = d.Write([]byte{c})
		}
		out, tokens, err := d.finish()
		if err != nil || out.Review != "done" || (tc.tokens < 0 && tokens != nil) || (tc.tokens >= 0 && (tokens == nil || *tokens != tc.tokens)) {
			t.Errorf("%s: outcome=%v tokens=%v error=%v", tc.driver, out, tokens, err)
		}
	}
}
