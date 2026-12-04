"use client";

import React, { useState } from "react";
import { useRouter, useSearchParams } from "next/navigation";
import { useAuth } from "@/hooks/useAuth";

export function LoginView() {
  const router = useRouter();
  const searchParams = useSearchParams();
  const { login, loading } = useAuth();

  const [identifier, setIdentifier] = useState("");
  const [password, setPassword] = useState("");
  const [errorMessage, setErrorMessage] = useState("");

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    setErrorMessage("");
    try {
      await login(identifier, password);
      const redirect = searchParams.get("redirect") || "/dashboard";
      router.replace(redirect.startsWith("/") ? redirect : "/dashboard");
    } catch (err) {
      setErrorMessage(err instanceof Error ? err.message : "Unable to sign in. Verify your credentials.");
    }
  }

  return (
    <div className="login-shell">
      <section className="login-card" aria-label="CampusDesk Academic ERP Sign In">
        <div className="login-brand">
          <span className="brand-mark" aria-hidden="true">CD</span>
          <div>
            <h1>CampusDesk ERP</h1>
            <p>Role-Based Academic Management Portal</p>
          </div>
        </div>

        {errorMessage && (
          <div className="notice-box danger" role="alert">
            {errorMessage}
          </div>
        )}

        <form onSubmit={handleSubmit}>
          <div className="erp-field" style={{ marginBottom: 14 }}>
            <label className="erp-field-label" htmlFor="login-identifier">
              Username or Email
            </label>
            <input
              id="login-identifier"
              value={identifier}
              onChange={(e) => setIdentifier(e.target.value)}
              type="text"
              className="erp-input"
              autoComplete="username"
              placeholder="Enter your institutional username or email"
              required
            />
          </div>

          <div className="erp-field" style={{ marginBottom: 18 }}>
            <label className="erp-field-label" htmlFor="login-password">
              Password
            </label>
            <input
              id="login-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              type="password"
              className="erp-input"
              autoComplete="current-password"
              placeholder="Enter your password"
              required
            />
          </div>

          <button type="submit" className="btn btn-primary" style={{ width: "100%" }} disabled={loading}>
            {loading ? "Signing in..." : "Sign In"}
          </button>
        </form>

        <p className="muted" style={{ margin: "16px 0 0", fontSize: 12 }}>
          Authorized access for HOD, Professor, and Student accounts. Refer to project documentation for
          initial seeded development accounts.
        </p>
      </section>
    </div>
  );
}
