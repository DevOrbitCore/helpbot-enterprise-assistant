/**
 * Persistent HTTP API client for CampusDesk Academic ERP Backend.
 * Automatically attaches Bearer token from localStorage and normalizes errors.
 */

import { authStore } from "./authStore.js";

const API_BASE = (import.meta.env.VITE_ERP_API_URL || "http://127.0.0.1:8100").replace(/\/+$/, "");
const TOKEN_KEY = "campusdesk_erp_token";

export function getStoredToken() {
  return localStorage.getItem(TOKEN_KEY) || "";
}

export function setStoredToken(token) {
  if (token) {
    localStorage.setItem(TOKEN_KEY, token);
  } else {
    localStorage.removeItem(TOKEN_KEY);
  }
}

export function getApiBaseUrl() {
  return API_BASE;
}

export function buildLibraryPdfUrl(bookId, download = false) {
  const token = encodeURIComponent(getStoredToken());
  return `${API_BASE}/api/library/${bookId}/file?download=${download ? "true" : "false"}&token=${token}`;
}

function handleSessionExpired() {
  setStoredToken("");
  authStore.user = null;
  authStore.notifications = [];
  authStore.initialized = true;

  if (typeof window !== "undefined") {
    window.dispatchEvent(new CustomEvent("campusdesk:session-expired"));
    if (window.location.pathname !== "/login") {
      window.location.assign("/login");
    }
  }
}

export async function apiRequest(path, options = {}) {
  const token = getStoredToken();
  const headers = {
    Accept: "application/json",
    ...(options.headers || {}),
  };

  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }

  const isFormData = typeof FormData !== "undefined" && options.body instanceof FormData;
  if (!isFormData && options.body && !headers["Content-Type"]) {
    headers["Content-Type"] = "application/json";
  }

  const response = await fetch(`${API_BASE}${path}`, {
    ...options,
    headers,
  });

  const contentType = response.headers.get("content-type") || "";
  const data = contentType.includes("application/json")
    ? await response.json()
    : await response.text();

  if (!response.ok) {
    if (response.status === 401 && path !== "/api/auth/login") {
      handleSessionExpired();
    }
    const message =
      (data && typeof data === "object" && (data.detail || data.message)) ||
      `Request failed with status ${response.status}`;
    const err = new Error(typeof message === "string" ? message : JSON.stringify(message));
    err.status = response.status;
    throw err;
  }

  return data;
}