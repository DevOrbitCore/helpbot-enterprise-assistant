/**
 * Optional isolated host-side HelpBot integration adapter.
 *
 * CampusDesk never depends on HelpBot being online: any failure degrades silently
 * and leaves all CampusDesk ERP workflows 100% functional.
 */

export const APPROVED_CONTEXT_KEYS = [
  "tenant_id",
  "application_id",
  "user_id",
  "role",
  "module_id",
  "screen_id",
  "route",
  "page_title",
  "locale",
] as const;

export type SafeHostContext = Record<(typeof APPROVED_CONTEXT_KEYS)[number], string>;

declare global {
  interface Window {
    HelpBotHostAdapter?: {
      getContext: () => SafeHostContext;
    };
  }
}

export function buildSafeHostContext(rawContext: Record<string, unknown> = {}): SafeHostContext {
  const safe = {} as SafeHostContext;
  for (const key of APPROVED_CONTEXT_KEYS) {
    const val = rawContext[key];
    safe[key] = typeof val === "string" ? val : String(val ?? "");
  }
  return safe;
}

export function registerHostAdapter(contextGetter: () => Record<string, unknown>): void {
  if (typeof window === "undefined") return;
  window.HelpBotHostAdapter = {
    getContext() {
      return buildSafeHostContext(contextGetter());
    },
  };
}

export function notifyHelpBotContextChanged(): void {
  if (typeof window === "undefined") return;
  window.dispatchEvent(new CustomEvent("helpbot:context-changed"));
}

export interface HelpBotInitResult {
  connected: boolean;
  reason: string;
}

export async function initHelpBotWidget(options: {
  apiBaseUrl: string;
  getContext: () => Record<string, unknown>;
  fetchImpl?: typeof fetch;
}): Promise<HelpBotInitResult> {
  const { apiBaseUrl, getContext, fetchImpl = globalThis.fetch } = options;
  registerHostAdapter(getContext);

  const normalizedBase = String(apiBaseUrl || "").replace(/\/+$/, "");
  if (!normalizedBase) {
    return { connected: false, reason: "HelpBot integration disabled or URL not configured." };
  }

  let config: { widget_script_url?: string };
  try {
    const response = await fetchImpl(`${normalizedBase}/api/widget-config`, {
      method: "GET",
      headers: { Accept: "application/json" },
    });
    if (!response.ok) {
      return {
        connected: false,
        reason: `HelpBot config endpoint returned HTTP ${response.status}.`,
      };
    }
    config = (await response.json()) as { widget_script_url?: string };
  } catch {
    return {
      connected: false,
      reason: "HelpBot service is offline — CampusDesk remains fully usable.",
    };
  }

  if (typeof document === "undefined" || !document.body || !config.widget_script_url) {
    return { connected: true, reason: "HelpBot config loaded." };
  }

  try {
    await loadWidgetModuleScript(config.widget_script_url);
    let element = document.querySelector("helpbot-assistant") as
      | (HTMLElement & { configure?: (cfg: unknown, getter: () => SafeHostContext) => Promise<void> })
      | null;
    if (!element) {
      element = document.createElement("helpbot-assistant") as HTMLElement & {
        configure?: (cfg: unknown, getter: () => SafeHostContext) => Promise<void>;
      };
      document.body.appendChild(element);
    }
    if (typeof element.configure === "function" && window.HelpBotHostAdapter) {
      await element.configure(config, () => window.HelpBotHostAdapter!.getContext());
    }
    return { connected: true, reason: "HelpBot connected." };
  } catch {
    return {
      connected: false,
      reason: "HelpBot widget script could not be loaded — CampusDesk remains usable.",
    };
  }
}

function loadWidgetModuleScript(scriptUrl: string): Promise<void> {
  return new Promise((resolve, reject) => {
    const existing = document.querySelector(`script[data-helpbot-src="${scriptUrl}"]`);
    if (existing) {
      resolve();
      return;
    }
    const script = document.createElement("script");
    script.type = "module";
    script.src = scriptUrl;
    script.setAttribute("data-helpbot-src", scriptUrl);
    script.onload = () => resolve();
    script.onerror = () => reject(new Error("Failed to load HelpBot widget script."));
    document.head.appendChild(script);
  });
}
