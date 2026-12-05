import { useCallback, useEffect, useRef, useState } from "react";
import { api, describe, type IssueSummary } from "@/api/client";
import { failure } from "@/shared/act";
import { boardStatuses } from "./boardMoves";
import type { ListQuery } from "./IssueListView";
import type { Status } from "./statusLabel";

type Column = { cards: IssueSummary[]; total?: number; next?: string; busy?: boolean; error?: string };
const empty: Column = { cards: [] };
const pageSize = 50;

/** Each status owns a server cursor and total, even while the column is folded. */
export function useBoardColumns(query: ListQuery, pulse: number, revision: number) {
  const [columns, setColumns] = useState<Partial<Record<Status, Column>>>({});
  const current = useRef(columns);
  const controller = useRef<AbortController | null>(null);
  const loading = useRef(new Set<Status>());
  // The parent keys the board by the serialized list query. Opening its detail
  // panel changes the URL, but it does not change any column's query.
  const [filters] = useState(query);
  useEffect(() => { current.current = columns; }, [columns]);

  const load = useCallback(async (status: Status, signal: AbortSignal, more = false) => {
    if (loading.current.has(status) || (filters.status && !filters.status.includes(status))) return;
    const previous = current.current[status] ?? empty;
    if (more && !previous.next) return;
    loading.current.add(status);
    setColumns((old) => ({ ...old, [status]: { ...old[status], cards: old[status]?.cards ?? [], busy: true, error: undefined } }));
    try {
      let cursor = more ? previous.next : undefined;
      const cards: IssueSummary[] = [];
      let total = 0;
      do {
        const answer = await api.GET("/issues", { params: { query: { ...filters, status: [status], limit: pageSize, cursor } }, signal });
        if (!answer.data) throw new Error(describe(answer.error, answer.response.status));
        cards.push(...answer.data.items);
        total = answer.data.total;
        cursor = answer.data.next_cursor ?? undefined;
      } while (!signal.aborted && !more && cursor && cards.length < previous.cards.length);
      if (signal.aborted) return;
      const combined = more ? [...previous.cards, ...cards] : cards;
      const unique = Array.from(new Map(combined.map((card) => [card.key, card])).values());
      setColumns((old) => ({ ...old, [status]: { cards: unique, total, next: cursor } }));
    } catch (reason) {
      if (!signal.aborted) setColumns((old) => ({ ...old, [status]: { ...previous, error: failure(reason) } }));
    } finally {
      if (!signal.aborted) loading.current.delete(status);
    }
  }, [filters]);

  useEffect(() => {
    const stop = new AbortController();
    controller.current = stop;
    loading.current.clear();
    for (const status of boardStatuses) void load(status, stop.signal);
    return () => stop.abort();
  }, [load, pulse, revision]);

  return {
    column: (status: Status): Column => filters.status && !filters.status.includes(status) ? { cards: [], total: 0 } : columns[status] ?? empty,
    loadMore: (status: Status) => {
      if (controller.current) void load(status, controller.current.signal, true);
    },
  };
}
