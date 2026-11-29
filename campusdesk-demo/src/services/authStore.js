import { reactive } from "vue";
import { apiRequest, getStoredToken, setStoredToken } from "./api.js";

export const authStore = reactive({
  user: null,
  initialized: false,
  loading: false,
  notifications: [],

  get isAuthenticated() {
    return Boolean(this.user && getStoredToken());
  },

  async init() {
    if (this.initialized) return;
    const token = getStoredToken();
    if (!token) {
      this.initialized = true;
      return;
    }
    try {
      const res = await apiRequest("/api/auth/me");
      this.user = res.user;
      await this.refreshNotifications();
    } catch {
      setStoredToken("");
      this.user = null;
    } finally {
      this.initialized = true;
    }
  },

  async login(identifier, password) {
    this.loading = true;
    try {
      const res = await apiRequest("/api/auth/login", {
        method: "POST",
        body: JSON.stringify({ identifier, password }),
      });
      setStoredToken(res.access_token);
      this.user = res.user;
      this.initialized = true;
      await this.refreshNotifications();
      return res.user;
    } finally {
      this.loading = false;
    }
  },

  async logout() {
    try {
      if (getStoredToken()) {
        await apiRequest("/api/auth/logout", { method: "POST" });
      }
    } catch {
      // Ignore network errors on logout and clear local session anyway.
    } finally {
      setStoredToken("");
      this.user = null;
      this.notifications = [];
    }
  },

  async refreshNotifications() {
    if (!this.user) {
      this.notifications = [];
      return;
    }
    try {
      this.notifications = await apiRequest("/api/notifications");
    } catch {
      this.notifications = [];
    }
  },
});
