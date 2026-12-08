/**
 * helpbot-loader.js
 * CampusDesk -> HelpBot Host Integration Loader & Adapter Contract.
 */

const APPROVED_CONTEXT_KEYS = [
  "tenant_id",
  "application_id",
  "user_id",
  "role",
  "module_id",
  "screen_id",
  "route",
  "page_title",
  "locale",
];

export function buildSafeHostContext(rawContext = {}) {
  const safe = {};
  for (const key of APPROVED_CONTEXT_KEYS) {
    const val = rawContext[key];
    safe[key] = typeof val === "string" ? val : String(val ?? "");
  }
  return safe;
}

export function registerHostAdapter(contextGetter) {
  if (typeof window === "undefined") return;
  window.HelpBotHostAdapter = {
    getContext() {
      return buildSafeHostContext(contextGetter());
    },
  };
}

export function clearHostAdapter() {
  if (typeof window === "undefined") return;
  delete window.HelpBotHostAdapter;
}

export function notifyHelpBotContextChanged() {
  if (typeof window === "undefined") return;
  window.dispatchEvent(new CustomEvent("helpbot:context-changed"));
}

/**
 * Unmount <helpbot-assistant> and clear window.HelpBotHostAdapter on logout or session expiry.
 */
export function destroyHelpBotWidget(doc = typeof document !== "undefined" ? document : null) {
  if (doc) {
    const element = doc.querySelector("helpbot-assistant");
    if (element && typeof element.remove === "function") {
      element.remove();
    }
  }
  clearHostAdapter();
}

/**
 * Initialize HelpBot widget ONLY when the user is authenticated.
 * Returns `{ connected: boolean, reason: string }` and never throws into host rendering.
 */
export async function initHelpBotWidget({
  apiBaseUrl,
  getContext,
  isAuthenticated = true,
  fetchImpl = globalThis.fetch,
  doc = typeof document !== "undefined" ? document : null,
}) {
  if (!isAuthenticated) {
    destroyHelpBotWidget(doc);
    return {
      connected: false,
      reason: "HelpBot is disabled until user authentication succeeds.",
    };
  }

  registerHostAdapter(getContext);

  const normalizedBase = String(apiBaseUrl || "").replace(/\/+$/, "");
  if (!normalizedBase) {
    return { connected: false, reason: "HelpBot API URL is not configured." };
  }

  let config;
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
    config = await response.json();
  } catch {
    return {
      connected: false,
      reason: "HelpBot service is offline — CampusDesk remains fully usable.",
    };
  }

  if (!doc || !doc.body) {
    return { connected: true, reason: "Config loaded (non-DOM environment).", config };
  }

  try {
    await _loadWidgetModuleScript(doc, config.widget_script_url);
    let element = doc.querySelector("helpbot-assistant");
    if (!element) {
      element = doc.createElement("helpbot-assistant");
      doc.body.appendChild(element);
    }
    if (typeof element.configure === "function") {
      await element.configure(config, () => window.HelpBotHostAdapter.getContext());
    }
    return { connected: true, reason: "HelpBot connected.", config };
  } catch {
    return {
      connected: false,
      reason: "HelpBot widget script could not be loaded — CampusDesk remains usable.",
    };
  }
}

function _loadWidgetModuleScript(doc, scriptUrl) {
  return new Promise((resolve, reject) => {
    const existing = doc.querySelector(`script[data-helpbot-src="${scriptUrl}"]`);
    if (existing) {
      resolve();
      return;
    }
    const script = doc.createElement("script");
    script.type = "module";
    script.src = scriptUrl;
    script.setAttribute("data-helpbot-src", scriptUrl);
    script.onload = () => resolve();
    script.onerror = () => reject(new Error("Failed to load HelpBot widget script."));
    doc.head.appendChild(script);
  });
}