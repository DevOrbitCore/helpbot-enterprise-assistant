import React, { Suspense } from "react";
import { LoginView } from "@/features/auth/LoginView";

export default function LoginPage() {
  return (
    <Suspense fallback={<div className="login-shell"><div className="login-card">Loading...</div></div>}>
      <LoginView />
    </Suspense>
  );
}
