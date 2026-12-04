"use client";

import React, { useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useAuth } from "@/hooks/useAuth";
import {
  buildSafeHostContext,
  initHelpBotWidget,
  notifyHelpBotContextChanged,
} from "@/services/helpbotLoader";
import { isRoleAllowedOnPath, matchRouteMeta, PORTAL_NAV_ITEMS } from "@/services/routes";
import { ContextPreviewCard } from "./ContextPreviewCard";

export function PortalShell({ children }: { children: React.ReactNode }) {
  const pathname = usePathname() || "/";
  const router = useRouter();
  const { user, initialized, isAuthenticated, notifications, logout, refreshNotifications } = useAuth();

  const [showNotifs, setShowNotifs] = useState(false);
  const [helpbotState, setHelpbotState] = useState({
    connected: false,
    reason: "HelpBot optional integration inactive",
  });

  const isPublic = pathname === "/login";
  const routeMeta = useMemo(() => matchRouteMeta(pathname), [pathname]);

  const currentContext = useMemo(
    () =>
      buildSafeHostContext({
        tenant_id: process.env.NEXT_PUBLIC_TENANT_ID || "campusdesk-erp",
        application_id: process.env.NEXT_PUBLIC_APPLICATION_ID || "campusdesk",
        user_id: user ? `${user.role}-${user.id}` : "anonymous",
        role: user?.role || "guest",
        module_id: routeMeta?.module_id || "general",
        screen_id: routeMeta?.screen_id || "home",
        route: pathname,
        page_title: routeMeta?.page_title || "CampusDesk ERP",
        locale: "en-US",
      }),
    [pathname, routeMeta, user]
  );

  const contextRef = useRef(currentContext);
  contextRef.current = currentContext;

  useEffect(() => {
    if (!initialized) return;
    if (isPublic) {
      if (isAuthenticated) {
        router.replace("/dashboard");
      }
      return;
    }
    if (!isAuthenticated) {
      router.replace(`/login?redirect=${encodeURIComponent(pathname)}`);
      return;
    }
    if (user && !isRoleAllowedOnPath(pathname, user.role)) {
      router.replace("/dashboard");
    }
  }, [initialized, isAuthenticated, isPublic, pathname, router, user]);

  useEffect(() => {
    setShowNotifs(false);
    notifyHelpBotContextChanged();
  }, [pathname, user?.id, user?.role]);

  useEffect(() => {
    const helpbotUrl = process.env.NEXT_PUBLIC_HELPBOT_API_URL || "";
    if (!helpbotUrl) {
      setHelpbotState({ connected: false, reason: "HelpBot integration not configured (Portal Active)" });
      return;
    }
    void initHelpBotWidget({
      apiBaseUrl: helpbotUrl,
      getContext: () => contextRef.current,
    }).then(setHelpbotState);
  }, []);

  if (isPublic) {
    return <>{children}</>;
  }

  if (!initialized || !isAuthenticated || !user) {
    return (
      <div className="login-shell">
        <div className="login-card">
          <p className="muted" style={{ margin: 0, textAlign: "center" }}>
            Loading CampusDesk ERP session...
          </p>
        </div>
      </div>
    );
  }

  const visibleNavItems = PORTAL_NAV_ITEMS.filter((item) => item.roles.includes(user.role));
  const roleLabel = user.role === "hod" ? "HOD" : user.role === "professor" ? "Professor" : "Student";

  async function handleLogout() {
    setShowNotifs(false);
    await logout();
    router.replace("/login");
  }

  return (
    <div className="portal-shell">
      <aside className="portal-sidebar" aria-label="CampusDesk Academic ERP navigation">
        <div className="brand-block">
          <span className="brand-mark" aria-hidden="true">CD</span>
          <div className="brand-text">
            <h1>CampusDesk</h1>
            <p>Academic ERP Portal</p>
          </div>
        </div>

        <nav aria-label="Portal modules">
          <div className="nav-section-label">Modules ({roleLabel})</div>
          <ul className="nav-list">
            {visibleNavItems.map((item) => {
              const isActive = pathname === item.path || pathname.startsWith(`${item.path}/`);
              return (
                <li key={item.path}>
                  <Link className={`nav-link ${isActive ? "active" : ""}`} href={item.path}>
                    <span className="nav-link-text">
                      <span className="nav-link-title">{item.page_title}</span>
                      {item.nav_subtitle && <small>{item.nav_subtitle}</small>}
                    </span>
                  </Link>
                </li>
              );
            })}
          </ul>
        </nav>

        <div className="sidebar-footer">
          <strong>{user.full_name}</strong>
          <div>{user.email}</div>
          <div style={{ marginTop: 6 }}>
            Independent ERP stack (.NET 10 + SQL Server). HelpBot remains an optional external service.
          </div>
        </div>
      </aside>

      <div className="portal-main">
        <header className="portal-header">
          <div className="header-meta">
            <span className="header-breadcrumb">CampusDesk ERP / {currentContext.page_title}</span>
            <h2>{currentContext.page_title}</h2>
            <div className="context-tags">
              <span className="tag">
                <span className="tag-label">Role</span>
                <span className="tag-value">{roleLabel}</span>
              </span>
              <span className="tag">
                <span className="tag-label">Module</span>
                <span className="tag-value">{currentContext.module_id}</span>
              </span>
              <span className="tag">
                <span className="tag-label">Route</span>
                <span className="tag-value">{currentContext.route}</span>
              </span>
            </div>
          </div>

          <div className="header-controls">
            <span className={`status-badge ${helpbotState.connected ? "online" : "offline"}`}>
              <span className="status-dot" aria-hidden="true" />
              {helpbotState.connected ? "HelpBot Connected" : "HelpBot Offline (Portal Active)"}
            </span>

            <button
              type="button"
              className="btn btn-sm"
              aria-label="Toggle notifications"
              onClick={() => {
                const next = !showNotifs;
                setShowNotifs(next);
                if (next) void refreshNotifications();
              }}
            >
              Notifications ({notifications.length})
            </button>

            <button type="button" className="btn btn-sm btn-subtle-danger" onClick={handleLogout}>
              Sign Out
            </button>

            {showNotifs && (
              <div className="notif-popover" role="region" aria-label="Notifications">
                <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center" }}>
                  <strong>Notifications</strong>
                  <button type="button" className="btn btn-sm" onClick={() => setShowNotifs(false)}>
                    Close
                  </button>
                </div>
                {notifications.length === 0 ? (
                  <p className="muted" style={{ margin: "10px 0 0" }}>
                    No pending notifications.
                  </p>
                ) : (
                  notifications.map((n) => (
                    <button
                      key={n.id}
                      type="button"
                      className="notif-item"
                      onClick={() => {
                        setShowNotifs(false);
                        router.push(n.route);
                      }}
                    >
                      <div className="cell-primary" style={{ fontSize: 13 }}>
                        {n.title}
                      </div>
                      <div className="muted" style={{ fontSize: 12 }}>
                        {n.detail}
                      </div>
                    </button>
                  ))
                )}
              </div>
            )}
          </div>
        </header>

        <main className="portal-content">
          <ContextPreviewCard context={currentContext} statusReason={helpbotState.reason} />
          {children}
        </main>
      </div>
    </div>
  );
}
