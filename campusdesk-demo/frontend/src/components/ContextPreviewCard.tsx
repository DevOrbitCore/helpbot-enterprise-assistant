"use client";

import React from "react";
import type { SafeHostContext } from "@/services/helpbotLoader";

interface ContextPreviewCardProps {
  context: SafeHostContext;
  statusReason: string;
}

export function ContextPreviewCard({ context, statusReason }: ContextPreviewCardProps) {
  return (
    <details className="card context-card">
      <summary className="context-summary">
        <span>Active Portal Context (Host Adapter Metadata)</span>
        <span className="muted" style={{ fontSize: 12 }}>
          {statusReason}
        </span>
      </summary>
      <div className="context-body">
        <pre className="context-code">{JSON.stringify(context, null, 2)}</pre>
      </div>
    </details>
  );
}
