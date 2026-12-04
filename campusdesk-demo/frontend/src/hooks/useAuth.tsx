"use client";

import React, { createContext, useCallback, useContext, useEffect, useState } from "react";
import { apiRequest, getStoredToken, setStoredToken } from "@/services/apiClient";
import type { AuthenticatedUser, LoginResponse, NotificationItem } from "@/types/erp";

interface AuthContextValue {
  user: AuthenticatedUser | null;
  initialized: boolean;
  loading: boolean;
  isAuthenticated: boolean;
  notifications: NotificationItem[];
  login: (identifier: string, password: string) => Promise<AuthenticatedUser>;
  logout: () => Promise<void>;
  refreshNotifications: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUser] = useState<AuthenticatedUser | null>(null);
  const [initialized, setInitialized] = useState(false);
  const [loading, setLoading] = useState(false);
  const [notifications, setNotifications] = useState<NotificationItem[]>([]);

  const refreshNotifications = useCallback(async () => {
    if (!getStoredToken()) {
      setNotifications([]);
      return;
    }
    try {
      const items = await apiRequest<NotificationItem[]>("/api/notifications");
      setNotifications(items);
    } catch {
      setNotifications([]);
    }
  }, []);

  useEffect(() => {
    let active = true;
    async function init() {
      const token = getStoredToken();
      if (!token) {
        if (active) setInitialized(true);
        return;
      }
      try {
        const res = await apiRequest<{ user: AuthenticatedUser }>("/api/auth/me");
        if (active) {
          setUser(res.user);
          await refreshNotifications();
        }
      } catch {
        setStoredToken("");
        if (active) setUser(null);
      } finally {
        if (active) setInitialized(true);
      }
    }
    void init();
    return () => {
      active = false;
    };
  }, [refreshNotifications]);

  const login = useCallback(
    async (identifier: string, password: string) => {
      setLoading(true);
      try {
        const res = await apiRequest<LoginResponse>("/api/auth/login", {
          method: "POST",
          body: JSON.stringify({ identifier, password }),
        });
        setStoredToken(res.access_token);
        setUser(res.user);
        setInitialized(true);
        await refreshNotifications();
        return res.user;
      } finally {
        setLoading(false);
      }
    },
    [refreshNotifications]
  );

  const logout = useCallback(async () => {
    try {
      if (getStoredToken()) {
        await apiRequest("/api/auth/logout", { method: "POST" });
      }
    } catch {
      // Clear local session even if backend is unreachable
    } finally {
      setStoredToken("");
      setUser(null);
      setNotifications([]);
    }
  }, []);

  return (
    <AuthContext.Provider
      value={{
        user,
        initialized,
        loading,
        isAuthenticated: Boolean(user && getStoredToken()),
        notifications,
        login,
        logout,
        refreshNotifications,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error("useAuth must be used inside AuthProvider");
  }
  return ctx;
}
