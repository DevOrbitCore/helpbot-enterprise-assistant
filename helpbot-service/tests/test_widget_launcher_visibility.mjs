import assert from "node:assert/strict";
import test from "node:test";

globalThis.HTMLElement = class {
  attachShadow() {
    this.shadowRoot = {};
  }
};
globalThis.customElements = {
  get: () => false,
  define: () => {},
};

const { HelpBotAssistantElement } = await import("../widget/src/helpbot-widget.js");

function createWidget() {
  const widget = new HelpBotAssistantElement();
  const attributes = new Map();
  const classes = new Set();
  const panel = { hidden: true };
  const launcher = {
    classList: {
      toggle(name, enabled) {
        if (enabled) classes.add(name);
        else classes.delete(name);
      },
      contains: (name) => classes.has(name),
    },
    setAttribute: (name, value) => attributes.set(name, value),
    getAttribute: (name) => attributes.get(name) ?? null,
    removeAttribute: (name) => attributes.delete(name),
    hasAttribute: (name) => attributes.has(name),
    focus() {},
  };
  const input = { focus() {} };
  widget.shadowRoot.querySelector = (selector) => {
    if (selector === ".hb-panel") return panel;
    if (selector === '[data-action="toggle-open"]') return launcher;
    if (selector === '[data-role="input"]') return input;
    return null;
  };
  return { widget, panel, launcher };
}

test("launcher renders initially visible without duplicate class attributes", () => {
  const widget = new HelpBotAssistantElement();
  widget.shadowRoot.querySelector = () => null;
  widget._renderShell();

  const launcher = widget.shadowRoot.innerHTML.match(
    /<button\b(?=[^>]*class="hb-launcher)[^>]*>/
  )?.[0];

  assert.ok(launcher);
  assert.equal((launcher.match(/\bclass=/g) || []).length, 1);
  assert.match(launcher, /class="hb-launcher "/);
  assert.match(launcher, /aria-expanded="false"/);
  assert.match(launcher, /aria-hidden="false"/);
  assert.doesNotMatch(launcher, /\sinert(?:\s|>)/);

  const openWidget = new HelpBotAssistantElement();
  openWidget._isOpen = true;
  openWidget.shadowRoot.querySelector = () => null;
  openWidget._renderShell();

  const openLauncher = openWidget.shadowRoot.innerHTML.match(
    /<button\b(?=[^>]*class="hb-launcher)[^>]*>/
  )?.[0];

  assert.ok(openLauncher);
  assert.equal((openLauncher.match(/\bclass=/g) || []).length, 1);
  assert.match(openLauncher, /class="hb-launcher is-hidden"/);
  assert.match(openLauncher, /aria-expanded="true"/);
  assert.match(openLauncher, /aria-hidden="true"/);
  assert.match(openLauncher, /\sinert(?:\s|>)/);
});

test("launcher follows open and closed widget state", () => {
  const { widget, panel, launcher } = createWidget();

  assert.equal(widget._isOpen, false);
  widget._setOpen(true);
  assert.equal(panel.hidden, false);
  assert.equal(launcher.classList.contains("is-hidden"), true);
  assert.equal(launcher.getAttribute("aria-expanded"), "true");
  assert.equal(launcher.getAttribute("aria-hidden"), "true");
  assert.equal(launcher.hasAttribute("inert"), true);

  widget._setOpen(false);
  assert.equal(panel.hidden, true);
  assert.equal(launcher.classList.contains("is-hidden"), false);
  assert.equal(launcher.getAttribute("aria-expanded"), "false");
  assert.equal(launcher.getAttribute("aria-hidden"), "false");
  assert.equal(launcher.hasAttribute("inert"), false);
});

test("repeated state changes keep one launcher synchronized", () => {
  const { widget, panel, launcher } = createWidget();
  widget._isExpanded = true;

  widget._setOpen(true);
  widget._setOpen(true);
  assert.equal(panel.hidden, false);
  assert.equal(launcher.classList.contains("is-hidden"), true);
  assert.equal(launcher.getAttribute("aria-expanded"), "true");
  assert.equal(launcher.getAttribute("aria-hidden"), "true");
  assert.equal(launcher.hasAttribute("inert"), true);

  widget._setOpen(false);
  assert.equal(panel.hidden, true);
  assert.equal(launcher.classList.contains("is-hidden"), false);
  assert.equal(launcher.getAttribute("aria-expanded"), "false");
  assert.equal(launcher.getAttribute("aria-hidden"), "false");
  assert.equal(launcher.hasAttribute("inert"), false);

  widget._setOpen(true);
  assert.equal(panel.hidden, false);
  assert.equal(launcher.classList.contains("is-hidden"), true);
  assert.equal(launcher.getAttribute("aria-expanded"), "true");
  assert.equal(launcher.getAttribute("aria-hidden"), "true");
  assert.equal(launcher.hasAttribute("inert"), true);

  widget._setOpen(false);
  assert.equal(widget._isExpanded, true);
  assert.equal(panel.hidden, true);
  assert.equal(launcher.classList.contains("is-hidden"), false);
  assert.equal(launcher.getAttribute("aria-expanded"), "false");
  assert.equal(launcher.getAttribute("aria-hidden"), "false");
  assert.equal(launcher.hasAttribute("inert"), false);
});
