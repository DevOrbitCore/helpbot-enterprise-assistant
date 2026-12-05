<template>
  <div class="login-shell">
    <section class="login-card" aria-label="CampusDesk Academic ERP Sign In">
      <div class="login-brand">
        <span class="brand-mark" aria-hidden="true">CD</span>
        <div>
          <h1>CampusDesk ERP</h1>
          <p>Role-Based Academic Management Portal</p>
        </div>
      </div>

      <div v-if="errorMessage" class="notice-box danger" role="alert">
        {{ errorMessage }}
      </div>

      <form class="login-form" @submit.prevent="handleSubmit">
        <div class="erp-field">
          <label class="erp-field-label" for="login-identifier">Username or Email</label>
          <input
            id="login-identifier"
            v-model="identifier"
            type="text"
            class="erp-input"
            autocomplete="username"
            placeholder="Enter your institutional username or email"
            required
          />
        </div>

        <div class="erp-field">
          <label class="erp-field-label" for="login-password">Password</label>
          <div class="password-input-wrap">
            <input
              id="login-password"
              v-model="password"
              :type="showPassword ? 'text' : 'password'"
              class="erp-input"
              autocomplete="current-password"
              placeholder="Enter your password"
              required
            />
            <button
              type="button"
              class="password-toggle-btn"
              :aria-label="showPassword ? 'Hide password' : 'Show password'"
              :aria-pressed="showPassword ? 'true' : 'false'"
              @click="showPassword = !showPassword"
            >
              <svg
                v-if="showPassword"
                width="16"
                height="16"
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                stroke-width="2"
                stroke-linecap="round"
                stroke-linejoin="round"
                aria-hidden="true"
              >
                <path d="M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94" />
                <path d="M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19" />
                <line x1="1" y1="1" x2="23" y2="23" />
              </svg>
              <svg
                v-else
                width="16"
                height="16"
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                stroke-width="2"
                stroke-linecap="round"
                stroke-linejoin="round"
                aria-hidden="true"
              >
                <path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z" />
                <circle cx="12" cy="12" r="3" />
              </svg>
            </button>
          </div>
        </div>

        <button
          type="submit"
          class="btn btn-primary btn-full"
          :disabled="authStore.loading"
        >
          {{ authStore.loading ? "Signing in..." : "Sign In" }}
        </button>
      </form>

      <p class="login-footer-note">
        Authorized access for HOD, Professor, and Student accounts. Refer to project documentation
        for initial seeded development accounts.
      </p>
    </section>
  </div>
</template>

<script setup>
import { ref } from "vue";
import { useRoute, useRouter } from "vue-router";
import { authStore } from "../services/authStore.js";

const route = useRoute();
const router = useRouter();

const identifier = ref("");
const password = ref("");
const showPassword = ref(false);
const errorMessage = ref("");

async function handleSubmit() {
  errorMessage.value = "";
  try {
    await authStore.login(identifier.value, password.value);
    const redirect = typeof route.query.redirect === "string" ? route.query.redirect : "/dashboard";
    router.replace(redirect);
  } catch (err) {
    errorMessage.value = err.message || "Unable to sign in. Verify your credentials.";
  }
}
</script>
