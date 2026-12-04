import React from "react";
import type { Metadata } from "next";
import "@/styles/portal.css";
import { AuthProvider } from "@/hooks/useAuth";
import { PortalShell } from "@/components/PortalShell";

export const metadata: Metadata = {
  title: "CampusDesk — Role-Based Academic ERP",
  description: "CampusDesk Academic ERP built with Next.js App Router, React, TypeScript, and ASP.NET Core 10.",
};

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body>
        <AuthProvider>
          <PortalShell>{children}</PortalShell>
        </AuthProvider>
      </body>
    </html>
  );
}
