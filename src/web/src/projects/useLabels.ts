import { useCallback, useEffect, useState } from "react";
import { api, describe, type Schemas } from "@/api/client";

export type Label = Schemas["Label"];

/**
 * The label set of a project, asked once per load and shared by every place
 * that offers a choice from it — the issue form, the epic form and the list
 * filter. Each of them asking for itself meant the same list travelled again
 * on every mount, and a form opened from a list asked twice before it was
 * drawn once.
 *
 * A request that failed is not an answer worth keeping: it leaves the map, so
 * the next screen asks again rather than inheriting an empty set forever.
 */
let asked = new Map<string, Promise<Label[]>>();

function labelsOf(cache: typeof asked, project: string): Promise<Label[]> {
  const pending = cache.get(project);

  if (pending !== undefined) {
    return pending;
  }

  const fresh = (async () => {
    try {
      const { data, error, response } = await api.GET("/projects/{key}/labels", {
        params: { path: { key: project } },
      });

      if (data === undefined) {
        throw new Error(describe(error, response.status));
      }

      return data;
    } catch (problem) {
      cache.delete(project);
      throw problem;
    }
  })();

  cache.set(project, fresh);

  return fresh;
}

/**
 * Ask again next time: the label set of this project was written to. Without a
 * project it starts a fresh session cache. Outstanding reads and writes
 * still belong to the previous session.
 */
export function forgetLabels(project?: string): void {
  if (project === undefined) {
    asked = new Map();
  } else {
    asked.delete(project);
  }
}

export type Labels = {
  /** What the project has, empty until the answer arrives or when it never did. */
  labels: Label[];
  /**
   * Create a label under this project and hand it back, so a picker can attach
   * what a writer just named. Throws the refusal as its message.
   */
  create: (name: string) => Promise<Label>;
};

/** One empty set, so that a consumer's memo does not see a new one on every render. */
const none: Label[] = [];

export function useLabels(project: string | undefined): Labels {
  const cache = asked;
  // What is held belongs to the project it was asked for: a screen that stays
  // mounted while the address moves on offers none rather than the labels of
  // the project it came from.
  const [held, setHeld] = useState<{ of: string; labels: Label[] }>();
  const labels = held !== undefined && held.of === project ? held.labels : none;
  const setLabels = useCallback((of: string, known: Label[]) => setHeld({ of, labels: known }), []);

  useEffect(() => {
    if (project === undefined) {
      return;
    }

    let current = true;

    void labelsOf(cache, project).then(
      (known) => {
        if (current) setLabels(project, known);
      },
      () => {
        if (current) setLabels(project, []);
      },
    );

    return () => {
      current = false;
    };
  }, [cache, project, setLabels]);

  const create = useCallback(
    async (name: string): Promise<Label> => {
      const key = project!;
      const { data, error, response } = await api.POST("/projects/{key}/labels", {
        params: { path: { key } },
        body: { name, group: null, description: null },
      });

      if (data === undefined) {
        throw new Error(describe(error, response.status));
      }

      // The shared set grows with it, so the next screen sees the label
      // without a second round trip.
      const known = [...(cache.has(key) ? await labelsOf(cache, key) : []), data];
      cache.set(key, Promise.resolve(known));
      setLabels(key, known);

      return data;
    },
    [cache, project, setLabels],
  );

  return { labels, create };
}
