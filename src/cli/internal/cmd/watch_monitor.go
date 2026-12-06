package cmd

import (
	"context"
	"errors"
	"fmt"
	"time"

	"github.com/datavisionzero/planaffe/src/cli/internal/api"
	"github.com/datavisionzero/planaffe/src/cli/internal/client"
	"github.com/datavisionzero/planaffe/src/cli/internal/exit"
	"github.com/google/uuid"
)

type watchMonitor struct {
	client *client.Client
	id     uuid.UUID
	signal api.RunnerSignal
}

func (m *watchMonitor) send(ctx context.Context, signal string) error {
	ctx, cancel := context.WithTimeout(ctx, 6*time.Second)
	defer cancel()
	body := m.signal
	body.Signal = signal
	_, err := client.Checked(m.client.SignalRunnerWithResponse(ctx, m.id, body))
	return err
}

func (m *watchMonitor) start(ctx context.Context, stop context.CancelCauseFunc) (func() error, error) {
	if err := m.send(ctx, "connect"); err != nil {
		return nil, err
	}
	pulses, cancel := context.WithCancel(ctx)
	done := make(chan struct{})
	go func() {
		defer close(done)
		ticker := time.NewTicker(15 * time.Second)
		defer ticker.Stop()
		for {
			select {
			case <-pulses.Done():
				return
			case <-ticker.C:
				err := m.send(pulses, "heartbeat")
				var f *client.Failure
				if errors.As(err, &f) && (f.Code == exit.Conflict || f.Code == exit.Refused || f.Code == exit.Denied) {
					stop(fmt.Errorf("runner session ended: %w", err))
					return
				}
			}
		}
	}()
	return func() error { cancel(); <-done; return m.send(context.WithoutCancel(ctx), "disconnect") }, nil
}

type watchedRun struct {
	id      uuid.UUID
	outcome string
	tokens  *int64
}

func (m *watchMonitor) report(ctx context.Context, run watchedRun, issue string) error {
	ctx, cancel := context.WithTimeout(ctx, 8*time.Second)
	defer cancel()
	_, err := client.Checked(m.client.ReportRunnerRunWithResponse(ctx, m.id, run.id, api.RunnerRunReport{
		Session: m.signal.Session, Issue: &issue, Outcome: run.outcome, Tokens: run.tokens,
	}))
	return err
}
