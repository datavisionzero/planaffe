import { lazy, Suspense, useCallback, useEffect, useState } from "react";
import { api, whenSignedOut, type Me } from "@/api/client";
import { AuthFrame, SignIn } from "@/session/SignIn";
import { Button } from "@/components/ui/button";
import { SessionProvider } from "@/session/Session";
import { Activate } from "@/session/Activate";
import { Recover } from "@/session/Recover";
import { DeviceLogin } from "@/session/DeviceLogin";
import { forgetDrafts } from "@/shared/storage";
import { forgetLabels } from "@/projects/useLabels";
import { Shell } from "@/shell/Shell";
import { useLocation, useNavigate } from "react-router";

const McpConsent = lazy(() => import("@/session/McpConsent").then(module => ({ default: module.McpConsent })));

/**
 * Whether this browser is somebody, which decides the first screen.
 *
 * Every load asks whether the browser's opaque session cookie admits a user.
 * The shell appears once that answers; an absent, expired or revoked session
 * returns to password sign-in.
 */
type Standing =
  | { at: "asking" }
  | { at: "unreachable" }
  | { at: "signing-out" }
  | { at: "sign-out-failed" }
  | { at: "stranger" }
  | { at: "known"; me: Me };

export function App() {
  const [standing, setStanding] = useState<Standing>({ at: "asking" });
  const location = useLocation();
  const navigate = useNavigate();
  const signedIn = useCallback((me: Me) => {
    forgetLabels();
    setStanding({ at: "known", me });
  }, []);

  useEffect(() => {
    if (standing.at !== "asking") {
      return;
    }

    let current = true;

    void (async () => {
      try {
        const { data, response } = await api.GET("/me");

        if (!current) {
          return;
        }

        if (data !== undefined) {
          signedIn(data);
        } else if (response.status === 401) {
          setStanding({ at: "stranger" });
        } else {
          setStanding({ at: "unreachable" });
        }
      } catch {
        if (current) {
          setStanding({ at: "unreachable" });
        }
      }
    })();

    return () => {
      current = false;
    };
  }, [signedIn, standing.at]);

  useEffect(
    () =>
      whenSignedOut(() => {
        setStanding({ at: "stranger" });
      }),
    [],
  );

  async function signOut() {
    forgetDrafts();
    setStanding({ at: "signing-out" });
    try {
      const { response } = await api.DELETE("/session");
      if (response.status === 204 || response.status === 401) {
        setStanding({ at: "stranger" });
        return;
      }
    } catch { /* The browser may still hold a valid session. */ }
    setStanding({ at: "sign-out-failed" });
  }

  if (location.pathname === "/activate") return <Activate onActivated={(me) => { signedIn(me); navigate("/"); }} />;
  if (location.pathname === "/recover") return <Recover />;

  // The confirmation page of ADR 0025 stands outside the shell, like the two
  // above: it is one decision about one console, not a screen of the product.
  // Somebody who is not signed in falls through to the sign-in below and is
  // left here afterwards rather than sent to the overview.
  if (location.pathname === "/device" && standing.at === "known") return <DeviceLogin me={standing.me} />;

  if (location.pathname === "/oauth/approve" && standing.at === "known") {
    return (
      <Suspense fallback={<p role="status">Loading the authorization request…</p>}>
        <McpConsent key={location.search} query={location.search} me={standing.me} />
      </Suspense>
    );
  }

  switch (standing.at) {
    case "asking":
      // Not a blank page: the frame of the sign-in screen is already the
      // truth, and only the sentence under it is waiting.
      return (
        <main aria-busy className="flex min-h-svh flex-col items-center justify-center gap-3 p-6 text-center">
          <div className="flex items-center gap-2 text-base font-semibold">
            <span aria-hidden className="size-4.5 animate-pulse rounded-sm bg-brand" />
            planaffe
          </div>
          <p role="status" className="text-sm text-muted-foreground">
            Checking your session…
          </p>
        </main>
      );

    case "unreachable":
      return (
        <main className="flex min-h-svh flex-col items-center justify-center gap-3 p-6 text-center">
          <p className="font-medium">The instance did not answer.</p>
          <button
            type="button"
            className="text-brand text-sm underline-offset-4 hover:underline"
            onClick={() => setStanding({ at: "asking" })}
          >
            Try again
          </button>
        </main>
      );

    case "signing-out":
      return <AuthFrame><p role="status">Signing out…</p></AuthFrame>;

    case "sign-out-failed":
      return <AuthFrame>
        <p role="alert">Sign-out could not be confirmed. This browser may still be signed in.</p>
        <Button onClick={() => void signOut()}>Retry sign-out</Button>
      </AuthFrame>;

    case "stranger":
      return <SignIn onSignedIn={(me) => { signedIn(me); if (location.pathname !== "/device" && location.pathname !== "/oauth/approve") navigate("/"); }} />;

    case "known":
      return (
        <SessionProvider value={{ me: standing.me, signOut }}>
          <Shell />
        </SessionProvider>
      );
  }
}
