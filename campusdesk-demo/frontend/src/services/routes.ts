import type { UserRole } from "@/types/erp";

export interface PortalRouteMeta {
  pattern: RegExp;
  path: string;
  roles: UserRole[];
  nav?: boolean;
  module_id: string;
  screen_id: string;
  page_title: string;
  nav_subtitle?: string;
}

export const PORTAL_NAV_ITEMS: PortalRouteMeta[] = [
  {
    pattern: /^\/dashboard$/,
    path: "/dashboard",
    roles: ["hod", "professor", "student"],
    nav: true,
    module_id: "dashboard",
    screen_id: "role-dashboard",
    page_title: "Dashboard",
    nav_subtitle: "Overview & Activity",
  },
  {
    pattern: /^\/profile$/,
    path: "/profile",
    roles: ["hod", "professor", "student"],
    nav: true,
    module_id: "profile",
    screen_id: "profile-view",
    page_title: "My Profile",
    nav_subtitle: "Identity & Verification",
  },
  {
    pattern: /^\/users$/,
    path: "/users",
    roles: ["hod"],
    nav: true,
    module_id: "user-management",
    screen_id: "user-directory",
    page_title: "User Management",
    nav_subtitle: "Students & Faculty",
  },
  {
    pattern: /^\/approvals$/,
    path: "/approvals",
    roles: ["hod"],
    nav: true,
    module_id: "profile-approvals",
    screen_id: "approval-queue",
    page_title: "Profile Approvals",
    nav_subtitle: "Review & Lock Control",
  },
  {
    pattern: /^\/courses$/,
    path: "/courses",
    roles: ["hod", "professor", "student"],
    nav: true,
    module_id: "courses",
    screen_id: "course-list",
    page_title: "Courses",
    nav_subtitle: "Catalog & Activities",
  },
  {
    pattern: /^\/library$/,
    path: "/library",
    roles: ["hod", "professor", "student"],
    nav: true,
    module_id: "library",
    screen_id: "library-catalog",
    page_title: "Academic Library",
    nav_subtitle: "PDF Books & Guides",
  },
  {
    pattern: /^\/fees$/,
    path: "/fees",
    roles: ["hod", "professor", "student"],
    nav: true,
    module_id: "fees",
    screen_id: "fee-dashboard",
    page_title: "Fee Information",
    nav_subtitle: "Billing & Demo Pay",
  },
  {
    pattern: /^\/exams$/,
    path: "/exams",
    roles: ["hod", "professor", "student"],
    nav: true,
    module_id: "exams",
    screen_id: "exam-list",
    page_title: "Online Exams",
    nav_subtitle: "Assessments & Results",
  },
];

export const ALL_ROUTE_RULES: PortalRouteMeta[] = [
  ...PORTAL_NAV_ITEMS,
  { pattern: /^\/profile\/edit$/, path: "/profile/edit", roles: ["professor", "student"], module_id: "profile", screen_id: "profile-edit", page_title: "Edit Profile" },
  { pattern: /^\/users\/new$/, path: "/users/new", roles: ["hod"], module_id: "user-management", screen_id: "user-create", page_title: "Create User Account" },
  { pattern: /^\/users\/\d+\/edit$/, path: "/users/:id/edit", roles: ["hod"], module_id: "user-management", screen_id: "user-edit", page_title: "Edit User Account" },
  { pattern: /^\/courses\/new$/, path: "/courses/new", roles: ["hod", "professor"], module_id: "courses", screen_id: "course-create", page_title: "Create Course" },
  { pattern: /^\/courses\/\d+\/edit$/, path: "/courses/:id/edit", roles: ["hod", "professor"], module_id: "courses", screen_id: "course-edit", page_title: "Edit Course" },
  { pattern: /^\/courses\/\d+$/, path: "/courses/:id", roles: ["hod", "professor", "student"], module_id: "courses", screen_id: "course-detail", page_title: "Course Workspace" },
  { pattern: /^\/library\/upload$/, path: "/library/upload", roles: ["hod", "professor"], module_id: "library", screen_id: "library-upload", page_title: "Upload Library PDF" },
  { pattern: /^\/library\/\d+\/edit$/, path: "/library/:id/edit", roles: ["hod", "professor"], module_id: "library", screen_id: "library-edit", page_title: "Edit Library Material" },
  { pattern: /^\/fees\/new$/, path: "/fees/new", roles: ["hod", "professor"], module_id: "fees", screen_id: "fee-create", page_title: "Assign Student Fee" },
  { pattern: /^\/fees\/\d+\/edit$/, path: "/fees/:id/edit", roles: ["hod", "professor"], module_id: "fees", screen_id: "fee-edit", page_title: "Edit Fee Assignment" },
  { pattern: /^\/fees\/\d+\/pay$/, path: "/fees/:id/pay", roles: ["student"], module_id: "fees", screen_id: "demo-payment-gateway", page_title: "Simulated Payment Gateway" },
  { pattern: /^\/exams\/new$/, path: "/exams/new", roles: ["hod", "professor"], module_id: "exams", screen_id: "exam-create", page_title: "Create Examination" },
  { pattern: /^\/exams\/\d+\/edit$/, path: "/exams/:id/edit", roles: ["hod", "professor"], module_id: "exams", screen_id: "exam-edit", page_title: "Edit Examination" },
  { pattern: /^\/exams\/\d+\/attempt$/, path: "/exams/:id/attempt", roles: ["student"], module_id: "exams", screen_id: "exam-attempt", page_title: "Examination Session" },
  { pattern: /^\/exams\/\d+\/evaluate$/, path: "/exams/:id/evaluate", roles: ["hod", "professor"], module_id: "exams", screen_id: "exam-evaluate", page_title: "Evaluate Examination" },
];

export function matchRouteMeta(pathname: string): PortalRouteMeta | null {
  return ALL_ROUTE_RULES.find((r) => r.pattern.test(pathname)) ?? null;
}

export function isRoleAllowedOnPath(pathname: string, role: UserRole): boolean {
  const matched = matchRouteMeta(pathname);
  if (!matched) return true;
  return matched.roles.includes(role);
}
