import { createRouter, createWebHistory } from "vue-router";
import { authStore } from "../services/authStore.js";

import LoginPage from "../pages/LoginPage.vue";
import DashboardPage from "../pages/DashboardPage.vue";
import ProfilePage from "../pages/ProfilePage.vue";
import ProfileEditPage from "../pages/ProfileEditPage.vue";
import UsersPage from "../pages/UsersPage.vue";
import UserFormPage from "../pages/UserFormPage.vue";
import ProfileApprovalsPage from "../pages/ProfileApprovalsPage.vue";
import CoursesPage from "../pages/CoursesPage.vue";
import CourseFormPage from "../pages/CourseFormPage.vue";
import CourseDetailPage from "../pages/CourseDetailPage.vue";
import LibraryPage from "../pages/LibraryPage.vue";
import LibraryFormPage from "../pages/LibraryFormPage.vue";
import FeesPage from "../pages/FeesPage.vue";
import FeeFormPage from "../pages/FeeFormPage.vue";
import DemoPaymentPage from "../pages/DemoPaymentPage.vue";
import ExamsPage from "../pages/ExamsPage.vue";
import ExamFormPage from "../pages/ExamFormPage.vue";
import ExamAttemptPage from "../pages/ExamAttemptPage.vue";
import ExamEvaluatePage from "../pages/ExamEvaluatePage.vue";

export const PORTAL_ROUTES = [
  {
    path: "/login",
    name: "login",
    component: LoginPage,
    meta: { public: true, page_title: "Sign In", module_id: "auth", screen_id: "login" },
  },
  {
    path: "/",
    redirect: "/dashboard",
  },
  {
    path: "/dashboard",
    name: "dashboard",
    component: DashboardPage,
    meta: {
      roles: ["hod", "professor", "student"],
      nav: true,
      module_id: "dashboard",
      screen_id: "role-dashboard",
      page_title: "Dashboard",
      nav_subtitle: "Overview & Activity",
    },
  },
  {
    path: "/profile",
    name: "profile",
    component: ProfilePage,
    meta: {
      roles: ["hod", "professor", "student"],
      nav: true,
      module_id: "profile",
      screen_id: "profile-view",
      page_title: "My Profile",
      nav_subtitle: "Identity & Verification",
    },
  },
  {
    path: "/profile/edit",
    name: "profile-edit",
    component: ProfileEditPage,
    meta: {
      roles: ["professor", "student"],
      module_id: "profile",
      screen_id: "profile-edit",
      page_title: "Edit Profile",
    },
  },
  {
    path: "/users",
    name: "users",
    component: UsersPage,
    meta: {
      roles: ["hod"],
      nav: true,
      module_id: "user-management",
      screen_id: "user-directory",
      page_title: "User Management",
      nav_subtitle: "Students & Faculty",
    },
  },
  {
    path: "/users/new",
    name: "user-create",
    component: UserFormPage,
    meta: {
      roles: ["hod"],
      module_id: "user-management",
      screen_id: "user-create",
      page_title: "Create User Account",
    },
  },
  {
    path: "/users/:id/edit",
    name: "user-edit",
    component: UserFormPage,
    meta: {
      roles: ["hod"],
      module_id: "user-management",
      screen_id: "user-edit",
      page_title: "Edit User Account",
    },
  },
  {
    path: "/approvals",
    name: "approvals",
    component: ProfileApprovalsPage,
    meta: {
      roles: ["hod"],
      nav: true,
      module_id: "profile-approvals",
      screen_id: "approval-queue",
      page_title: "Profile Approvals",
      nav_subtitle: "Review & Lock Control",
    },
  },
  {
    path: "/courses",
    name: "courses",
    component: CoursesPage,
    meta: {
      roles: ["hod", "professor", "student"],
      nav: true,
      module_id: "courses",
      screen_id: "course-list",
      page_title: "Courses",
      nav_subtitle: "Catalog & Activities",
    },
  },
  {
    path: "/courses/new",
    name: "course-create",
    component: CourseFormPage,
    meta: {
      roles: ["hod", "professor"],
      module_id: "courses",
      screen_id: "course-create",
      page_title: "Create Course",
    },
  },
  {
    path: "/courses/:id/edit",
    name: "course-edit",
    component: CourseFormPage,
    meta: {
      roles: ["hod", "professor"],
      module_id: "courses",
      screen_id: "course-edit",
      page_title: "Edit Course",
    },
  },
  {
    path: "/courses/:id",
    name: "course-detail",
    component: CourseDetailPage,
    meta: {
      roles: ["hod", "professor", "student"],
      module_id: "courses",
      screen_id: "course-detail",
      page_title: "Course Workspace",
    },
  },
  {
    path: "/library",
    name: "library",
    component: LibraryPage,
    meta: {
      roles: ["hod", "professor", "student"],
      nav: true,
      module_id: "library",
      screen_id: "library-catalog",
      page_title: "Academic Library",
      nav_subtitle: "PDF Books & Guides",
    },
  },
  {
    path: "/library/upload",
    name: "library-upload",
    component: LibraryFormPage,
    meta: {
      roles: ["hod", "professor"],
      module_id: "library",
      screen_id: "library-upload",
      page_title: "Upload Library PDF",
    },
  },
  {
    path: "/library/:id/edit",
    name: "library-edit",
    component: LibraryFormPage,
    meta: {
      roles: ["hod", "professor"],
      module_id: "library",
      screen_id: "library-edit",
      page_title: "Edit Library Material",
    },
  },
  {
    path: "/fees",
    name: "fees",
    component: FeesPage,
    meta: {
      roles: ["hod", "professor", "student"],
      nav: true,
      module_id: "fees",
      screen_id: "fee-dashboard",
      page_title: "Fee Information",
      nav_subtitle: "Billing & Demo Pay",
    },
  },
  {
    path: "/fees/new",
    name: "fee-create",
    component: FeeFormPage,
    meta: {
      roles: ["hod", "professor"],
      module_id: "fees",
      screen_id: "fee-create",
      page_title: "Assign Student Fee",
    },
  },
  {
    path: "/fees/:id/edit",
    name: "fee-edit",
    component: FeeFormPage,
    meta: {
      roles: ["hod", "professor"],
      module_id: "fees",
      screen_id: "fee-edit",
      page_title: "Edit Fee Assignment",
    },
  },
  {
    path: "/fees/:id/pay",
    name: "fee-pay",
    component: DemoPaymentPage,
    meta: {
      roles: ["student"],
      module_id: "fees",
      screen_id: "demo-payment-gateway",
      page_title: "Simulated Payment Gateway",
    },
  },
  {
    path: "/exams",
    name: "exams",
    component: ExamsPage,
    meta: {
      roles: ["hod", "professor", "student"],
      nav: true,
      module_id: "exams",
      screen_id: "exam-list",
      page_title: "Online Exams",
      nav_subtitle: "Assessments & Results",
    },
  },
  {
    path: "/exams/new",
    name: "exam-create",
    component: ExamFormPage,
    meta: {
      roles: ["hod", "professor"],
      module_id: "exams",
      screen_id: "exam-create",
      page_title: "Create Examination",
    },
  },
  {
    path: "/exams/:id/edit",
    name: "exam-edit",
    component: ExamFormPage,
    meta: {
      roles: ["hod", "professor"],
      module_id: "exams",
      screen_id: "exam-edit",
      page_title: "Edit Examination",
    },
  },
  {
    path: "/exams/:id/attempt",
    name: "exam-attempt",
    component: ExamAttemptPage,
    meta: {
      roles: ["student"],
      module_id: "exams",
      screen_id: "exam-attempt",
      page_title: "Examination Session",
    },
  },
  {
    path: "/exams/:id/evaluate",
    name: "exam-evaluate",
    component: ExamEvaluatePage,
    meta: {
      roles: ["hod", "professor"],
      module_id: "exams",
      screen_id: "exam-evaluate",
      page_title: "Evaluate Examination",
    },
  },
  {
    path: "/:pathMatch(.*)*",
    redirect: "/dashboard",
  },
];

const router = createRouter({
  history: createWebHistory(),
  routes: PORTAL_ROUTES,
});

router.beforeEach(async (to) => {
  if (!authStore.initialized) {
    await authStore.init();
  }

  if (to.meta?.public) {
    if (authStore.isAuthenticated) {
      return { path: "/dashboard" };
    }
    return true;
  }

  if (!authStore.isAuthenticated) {
    return { path: "/login", query: { redirect: to.fullPath } };
  }

  const allowedRoles = to.meta?.roles;
  if (Array.isArray(allowedRoles) && !allowedRoles.includes(authStore.user.role)) {
    return { path: "/dashboard" };
  }

  return true;
});

export default router;
