import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const FRONTEND_ROOT = path.resolve(__dirname, "..");

test("All required Next.js App Router pages exist", () => {
  const requiredPages = [
    "src/app/page.tsx",
    "src/app/layout.tsx",
    "src/app/login/page.tsx",
    "src/app/dashboard/page.tsx",
    "src/app/profile/page.tsx",
    "src/app/profile/edit/page.tsx",
    "src/app/users/page.tsx",
    "src/app/users/new/page.tsx",
    "src/app/users/[id]/edit/page.tsx",
    "src/app/approvals/page.tsx",
    "src/app/courses/page.tsx",
    "src/app/courses/new/page.tsx",
    "src/app/courses/[id]/page.tsx",
    "src/app/courses/[id]/edit/page.tsx",
    "src/app/library/page.tsx",
    "src/app/library/upload/page.tsx",
    "src/app/library/[id]/edit/page.tsx",
    "src/app/fees/page.tsx",
    "src/app/fees/new/page.tsx",
    "src/app/fees/[id]/edit/page.tsx",
    "src/app/fees/[id]/pay/page.tsx",
    "src/app/exams/page.tsx",
    "src/app/exams/new/page.tsx",
    "src/app/exams/[id]/edit/page.tsx",
    "src/app/exams/[id]/attempt/page.tsx",
    "src/app/exams/[id]/evaluate/page.tsx",
  ];

  for (const rel of requiredPages) {
    assert.equal(fs.existsSync(path.join(FRONTEND_ROOT, rel)), true, `Missing App Router page: ${rel}`);
  }
});

test("apiClient uses NEXT_PUBLIC_CAMPUSDESK_API_URL and never imports helpbot-service", () => {
  const apiSource = fs.readFileSync(path.join(FRONTEND_ROOT, "src/services/apiClient.ts"), "utf-8");
  assert.match(apiSource, /NEXT_PUBLIC_CAMPUSDESK_API_URL/);
  assert.doesNotMatch(apiSource, /helpbot-service/);
});

test("helpbotLoader degrades gracefully and strips non-approved context keys", () => {
  const loaderSource = fs.readFileSync(path.join(FRONTEND_ROOT, "src/services/helpbotLoader.ts"), "utf-8");
  assert.match(loaderSource, /APPROVED_CONTEXT_KEYS/);
  assert.match(loaderSource, /CampusDesk remains fully usable/);
  assert.doesNotMatch(loaderSource, /helpbot-service/);
});
