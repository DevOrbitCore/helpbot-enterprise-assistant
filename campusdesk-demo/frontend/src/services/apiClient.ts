/**
 * Centralized typed HTTP client for the CampusDesk ASP.NET Core Web API.
 * Uses NEXT_PUBLIC_CAMPUSDESK_API_URL (never hardcoded to production URLs).
 */

const TOKEN_KEY = "campusdesk_erp_token";

export function getApiBaseUrl(): string {
  const configured = process.env.NEXT_PUBLIC_CAMPUSDESK_API_URL || "http://localhost:8100";
  return configured.replace(/\/+$/, "");
}

export function getStoredToken(): string {
  if (typeof window === "undefined") return "";
  return window.localStorage.getItem(TOKEN_KEY) || "";
}

export function setStoredToken(token: string): void {
  if (typeof window === "undefined") return;
  if (token) {
    window.localStorage.setItem(TOKEN_KEY, token);
  } else {
    window.localStorage.removeItem(TOKEN_KEY);
  }
}

export function buildLibraryPdfUrl(bookId: number, download = false): string {
  const token = encodeURIComponent(getStoredToken());
  return `${getApiBaseUrl()}/api/library/${bookId}/file?download=${download ? "true" : "false"}&token=${token}`;
}

export class ApiError extends Error {
  status: number;
  constructor(message: string, status: number) {
    super(message);
    this.name = "ApiError";
    this.status = status;
  }
}

export async function apiRequest<T>(path: string, options: RequestInit = {}): Promise<T> {
  const token = getStoredToken();
  const headers = new Headers(options.headers || {});
  if (!headers.has("Accept")) {
    headers.set("Accept", "application/json");
  }
  if (token) {
    headers.set("Authorization", `Bearer ${token}`);
  }

  const isFormData = typeof FormData !== "undefined" && options.body instanceof FormData;
  if (!isFormData && options.body && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json");
  }

  const response = await fetch(`${getApiBaseUrl()}${path}`, {
    ...options,
    headers,
  });

  const contentType = response.headers.get("content-type") || "";
  const data = contentType.includes("application/json")
    ? await response.json()
    : await response.text();

  if (!response.ok) {
    const message =
      (data && typeof data === "object" && ("detail" in data || "message" in data)
        ? String((data as Record<string, unknown>).detail ?? (data as Record<string, unknown>).message)
        : "") || `Request failed with status ${response.status}`;
    throw new ApiError(message, response.status);
  }

  return data as T;
}
