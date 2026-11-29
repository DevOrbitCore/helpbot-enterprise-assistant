<template>
  <router-view v-if="isPublicRoute" />

  <div v-else class="portal-shell">
    <aside class="portal-sidebar" aria-label="CampusDesk Academic ERP navigation">
      <div class="brand-block">
        <span class="brand-mark" aria-hidden="true">CD</span>
        <div>
          <h1>CampusDesk ERP</h1>
          <p>Academic Operations Suite</p>
        </div>
      </div>

      <nav aria-label="Role modules">
        <div class="nav-section-label">{{ roleLabel }} Workspace</div>
        <ul class="nav-list">
          <li v-for="item in visibleNavItems" :key="item.path">
            <router-link class="nav-link" :to="item.path">
              <span class="nav-link-text">
                <span class="nav-link-title">{{ item.meta.page_title }}</span>
                <small>{{ item.meta.nav_subtitle }}</small>
              </span>
            </router-link>
          </li>
        </ul>
      </nav>

      <div class="sidebar-footer">
        <strong>{{ authStore.user?.department_name || "Academic Administration" }}</strong>
        Role: {{ roleLabel }} · HelpBot {{ helpbotState.connected ? "Connected" : "Offline" }}
      </div>
    </aside>

    <div class="portal-main">
      <header class="portal-header">
        <div class="header-meta">
          <span class="header-breadcrumb">CampusDesk ERP / {{ currentContext.page_title }}</span>
          <h2>{{ currentContext.page_title }}</h2>
        </div>

        <div class="header-controls">
          <button
            type="button"
            class="header-icon-btn"
            aria-label="Toggle notifications"
            @click="toggleNotifications"
          >
            <span>Notifications</span>
            <span v-if="authStore.notifications.length" class="notif-count">
              {{ authStore.notifications.length }}
            </span>
          </button>

          <button
            type="button"
            class="user-pill-btn"
            aria-label="Open user profile menu"
            @click="toggleProfileMenu"
          >
            <strong>{{ authStore.user?.full_name }}</strong>
            <span class="user-role-chip">{{ authStore.user?.role }}</span>
          </button>

          <button type="button" class="btn btn-sm btn-subtle-danger" @click="handleLogout">
            Logout
          </button>

          <div v-if="showNotifications" class="header-dropdown" role="region" aria-label="Notifications">
            <p class="dropdown-title">Notifications</p>
            <div v-if="!authStore.notifications.length" class="muted">No pending alerts.</div>
            <button
              v-for="n in authStore.notifications"
              :key="n.id"
              type="button"
              class="notif-item"
              :class="n.severity"
              @click="goToNotification(n.route)"
            >
              <strong>{{ n.title }}</strong>
              <span>{{ n.detail }}</span>
            </button>
          </div>

          <div v-if="showProfileMenu" class="header-dropdown" role="region" aria-label="User profile menu">
            <p class="dropdown-title">Signed In Account</p>
            <p style="margin: 0 0 4px"><strong>{{ authStore.user?.full_name }}</strong></p>
            <p class="muted" style="margin: 0 0 10px">
              {{ authStore.user?.email }} · {{ roleLabel }}
            </p>
            <div class="toolbar">
              <router-link class="btn btn-sm btn-primary" to="/profile" @click="showProfileMenu = false">
                View Profile
              </router-link>
              <button type="button" class="btn btn-sm btn-subtle-danger" @click="handleLogout">
                Sign Out
              </button>
            </div>
          </div>
        </div>
      </header>

      <main class="portal-content">
        <router-view v-slot="{ Component }">
          <Transition name="erp-page" mode="out-in">
            <component :is="Component" />
          </Transition>
        </router-view>
      </main>
    </div>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref, watch } from "vue";
import { useRoute, useRouter } from "vue-router";
import { PORTAL_ROUTES } from "./router/index.js";
import { authStore } from "./services/authStore.js";
import {
  buildSafeHostContext,
  initHelpBotWidget,
  notifyHelpBotContextChanged,
} from "./integrations/helpbot-loader.js";

const route = useRoute();
const router = useRouter();

const showNotifications = ref(false);
const showProfileMenu = ref(false);

const tenantId = import.meta.env.VITE_TENANT_ID || "campusdesk-erp";
const applicationId = import.meta.env.VITE_APPLICATION_ID || "campusdesk";
const helpbotApiUrl = import.meta.env.VITE_HELPBOT_API_URL || "http://127.0.0.1:8200";

const helpbotState = reactive({
  connected: false,
  reason: "Checking HelpBot service availability...",
});

const isPublicRoute = computed(() => Boolean(route.meta?.public));

const roleLabel = computed(() => {
  const r = authStore.user?.role;
  if (r === "hod") return "HOD";
  if (r === "professor") return "Professor";
  if (r === "student") return "Student";
  return "Guest";
});

const visibleNavItems = computed(() => {
  const role = authStore.user?.role;
  if (!role) return [];
  return PORTAL_ROUTES.filter(
    (r) => r.meta?.nav && Array.isArray(r.meta.roles) && r.meta.roles.includes(role)
  );
});

const currentContext = computed(() =>
  buildSafeHostContext({
    tenant_id: tenantId,
    application_id: applicationId,
    user_id: authStore.user ? `${authStore.user.role}-${authStore.user.id}` : "anonymous",
    role: authStore.user?.role || "guest",
    module_id: route.meta?.module_id || "general",
    screen_id: route.meta?.screen_id || "home",
    route: route.fullPath || "/",
    page_title: route.meta?.page_title || "CampusDesk ERP",
    locale: "en-US",
  })
);

function toggleNotifications() {
  showNotifications.value = !showNotifications.value;
  showProfileMenu.value = false;
  if (showNotifications.value) {
    authStore.refreshNotifications();
  }
}

function toggleProfileMenu() {
  showProfileMenu.value = !showProfileMenu.value;
  showNotifications.value = false;
}

function goToNotification(targetRoute) {
  showNotifications.value = false;
  if (targetRoute) router.push(targetRoute);
}

async function handleLogout() {
  showProfileMenu.value = false;
  showNotifications.value = false;
  await authStore.logout();
  router.push("/login");
}

watch(
  () => [route.fullPath, authStore.user?.id, authStore.user?.role],
  () => {
    showNotifications.value = false;
    showProfileMenu.value = false;
    notifyHelpBotContextChanged();
  }
);

onMounted(async () => {
  const result = await initHelpBotWidget({
    apiBaseUrl: helpbotApiUrl,
    getContext: () => currentContext.value,
  });
  helpbotState.connected = result.connected;
  helpbotState.reason = result.reason;
});
</script>
