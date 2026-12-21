/* @ds-bundle: {"format":4,"namespace":"Rotomeca","components":[{"name":"Button"},{"name":"PrimaryButton"},{"name":"SecondaryButton"},{"name":"TertiaryButton"},{"name":"DangerButton"},{"name":"IconButton"},{"name":"Link"},{"name":"Tag"},{"name":"Input"},{"name":"InputText"},{"name":"InputNumber"},{"name":"InputDate"},{"name":"InputTime"},{"name":"InputDateTime"},{"name":"InputSearch"},{"name":"InputPassword"},{"name":"InputEmail"},{"name":"InputTel"},{"name":"InputUrl"},{"name":"InputColor"},{"name":"InputRange"},{"name":"InputFile"},{"name":"Textarea"},{"name":"Select"},{"name":"Checkbox"},{"name":"Radio"},{"name":"Switch"},{"name":"SegmentedControl"},{"name":"Badge"},{"name":"Message"},{"name":"Helper"},{"name":"Tooltip"},{"name":"Spinner"},{"name":"Progress"},{"name":"Placeholder"},{"name":"Icon"},{"name":"Picture"},{"name":"Avatar"},{"name":"Date"},{"name":"Divider"},{"name":"Flexbox"},{"name":"Fragment"},{"name":"Alert"},{"name":"Callout"},{"name":"Quote"},{"name":"Card"},{"name":"Breadcrumb"},{"name":"Pagination"},{"name":"Tabs"},{"name":"Accordion"},{"name":"Toast"},{"name":"Fieldset"},{"name":"ButtonGroup"},{"name":"Menu"},{"name":"Stepper"},{"name":"SkipLinks"},{"name":"BackToTop"},{"name":"Dialog"},{"name":"Drawer"},{"name":"Header"},{"name":"Footer"},{"name":"SideNav"},{"name":"Table"},{"name":"ThemeSwitcher"}]} */
/* Rotomeca Design System 1.1.0 — Web Components rds-*. Icônes : Lucide (ISC). */
(() => {
  'use strict';

  // ════════════════════════════════════════════════════════════════════════════
  //  Socle
  // ════════════════════════════════════════════════════════════════════════════

  const NS = (window.Rotomeca = window.Rotomeca || {});
  const VERSION = '1.1.0';
  const reducedMotion = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  /** Feuilles de style construites, partagées par toutes les instances (une par source CSS). */
  const SHEETS = new Map();
  function sheetOf(css) {
    let sheet = SHEETS.get(css);
    if (!sheet) {
      sheet = new CSSStyleSheet();
      sheet.replaceSync(css);
      SHEETS.set(css, sheet);
    }
    return sheet;
  }

  /** Feuille ajoutée au document (composants en light DOM). */
  function adoptGlobal(key, css) {
    const flag = '__rds_' + key;
    if (document[flag]) return;
    document[flag] = true;
    document.adoptedStyleSheets = [...document.adoptedStyleSheets, sheetOf(css)];
  }

  /** Raccourcis de motion partagés : valeurs des tokens, avec repli. */
  const BASE_CSS = `
:host {
  box-sizing: border-box;
  --_d-instant: var(--ds-duration-instant, 100ms);
  --_d-short: var(--ds-duration-short, 150ms);
  --_d-medium: var(--ds-duration-medium, 200ms);
  --_d-long: var(--ds-duration-long, 300ms);
  --_ease: var(--ds-ease-standard, cubic-bezier(0.2, 0, 0, 1));
  --_ease-in: var(--ds-ease-emphasized-decelerate, cubic-bezier(0.05, 0.7, 0.1, 1));
  --_ease-out: var(--ds-ease-emphasized-accelerate, cubic-bezier(0.3, 0, 0.8, 0.15));
  --_ease-pop: var(--ds-ease-pop, cubic-bezier(0.2, 0, 0, 1));
  /* Effets (0 = coupé, 1 = actif) : ambiance Programmation. */
  --_fx-glow: var(--ds-fx-glow, 0);
  --_fx-sweep: var(--ds-fx-sweep, 0);
  --_fx-border: var(--ds-fx-border, 0);
  --_fx-cursor: var(--ds-fx-cursor, 0);
  --_fx-pulse: var(--ds-fx-pulse, 0);
}
/* Curseur de terminal clignotant (largeur nulle hors ambiance). */
.fx-cursor::after {
  content: ''; display: inline-block; vertical-align: -0.12em;
  width: calc(var(--_fx-cursor) * 0.55em); height: 1em; margin-left: calc(var(--_fx-cursor) * 0.15em);
  background: var(--ds-input-ring-1); border-radius: 1px;
  animation: rds-caret calc(var(--_fx-cursor) * 1.1s) steps(1) infinite;
}
@keyframes rds-caret { 50% { opacity: 0; } }
.sr-typed { position: absolute; width: 1px; height: 1px; overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; }
:host([hidden]) { display: none; }
*, *::before, *::after { box-sizing: inherit; }
.sr-only {
  position: absolute; width: 1px; height: 1px; margin: -1px; padding: 0;
  overflow: hidden; clip: rect(0 0 0 0); white-space: nowrap; border: 0;
}
@media (prefers-reduced-motion: reduce) {
  *, *::before, *::after { transition-duration: 1ms; animation-duration: 1ms; animation-iteration-count: 1; }
}`;

  const TEMPLATES = new WeakMap();
  function templateOf(C) {
    let tpl = TEMPLATES.get(C);
    if (!tpl) {
      tpl = document.createElement('template');
      tpl.innerHTML = C.template;
      TEMPLATES.set(C, tpl);
    }
    return tpl;
  }

  /**
   * Déclare des attributs reflétés sous forme de propriétés.
   * `spec` : { propriété: [attribut, 'string' | 'boolean' | 'number', défaut] }.
   */
  function defineAttrs(C, spec) {
    const observed = new Set(C.observedAttributes || []);
    for (const [prop, [attr, kind, def]] of Object.entries(spec)) {
      observed.add(attr);
      Object.defineProperty(C.prototype, prop, {
        configurable: true,
        get() {
          if (kind === 'boolean') return this.hasAttribute(attr);
          const raw = this.getAttribute(attr);
          if (kind === 'number') return raw === null || raw === '' ? def : Number(raw);
          return raw === null ? def : raw;
        },
        set(value) {
          if (kind === 'boolean') this.toggleAttribute(attr, !!value);
          else if (value === null || value === undefined) this.removeAttribute(attr);
          else this.setAttribute(attr, String(value));
        },
      });
    }
    Object.defineProperty(C, 'observedAttributes', { value: [...observed], configurable: true, writable: true });
  }

  /** Exécute `fn` une fois les enfants analysés (élément connecté pendant le parsing du HTML). */
  function whenParsed(el, fn) {
    if (document.readyState === 'loading' && !el.nextSibling) document.addEventListener('DOMContentLoaded', fn, { once: true });
    else fn();
  }

  /** Valeur numérique d'un token d'effet sur l'élément (0 hors ambiance Programmation). */
  function fxLevel(el, name) {
    return parseFloat(getComputedStyle(el).getPropertyValue(name)) || 0;
  }

  const TYPING = new WeakMap();
  /** Écrit `text` dans `el`, lettre par lettre si `--ds-fx-type` est actif (le texte complet reste lisible par les lecteurs d'écran). */
  function typeText(el, text, host) {
    clearInterval(TYPING.get(el));
    if (!text || reducedMotion() || fxLevel(host || el, '--ds-fx-type') <= 0) { el.textContent = text; return; }
    const sr = document.createElement('span');
    sr.className = 'sr-typed';
    sr.textContent = text;
    const vis = document.createElement('span');
    vis.setAttribute('aria-hidden', 'true');
    el.replaceChildren(sr, vis);
    let i = 0;
    const step = Math.max(12, Math.min(40, 700 / text.length));
    TYPING.set(el, setInterval(() => {
      i++;
      vis.textContent = text.slice(0, i);
      if (i >= text.length) { clearInterval(TYPING.get(el)); el.textContent = text; }
    }, step));
  }

  function define(tag, C) {
    if (!customElements.get(tag)) customElements.define(tag, C);
  }

  function hasContent(slot) {
    return !!slot && slot.assignedNodes({ flatten: true }).some(
      (n) => n.nodeType === Node.ELEMENT_NODE || !!n.textContent.trim(),
    );
  }

  /**
   * Élément de base : feuilles partagées, template compilé une fois, mises à jour regroupées
   * (microtâche), écouteurs nettoyés au disconnect (AbortController), états CSS `:state()`.
   */
  class BaseElement extends HTMLElement {
    static styles = '';
    static template = '';
    static light = false;
    static shadowOptions = { mode: 'open' };

    #changed = new Set();
    #pending = false;
    #built = false;
    #abort = null;

    constructor() {
      super();
      this.internals = this.attachInternals();
      const C = this.constructor;
      if (!C.light) {
        const root = this.attachShadow(C.shadowOptions);
        root.adoptedStyleSheets = [sheetOf(BASE_CSS), sheetOf(C.styles)];
        if (C.template) root.append(templateOf(C).content.cloneNode(true));
      }
    }

    get renderRoot() {
      return this.shadowRoot || this;
    }

    $(selector) {
      return this.renderRoot.querySelector(selector);
    }

    connectedCallback() {
      this.#abort = new AbortController();
      if (!this.#built) {
        this.#built = true;
        this.upgradeProperties();
        this.build();
      }
      if (this.shadowRoot)
        this.listen(this.shadowRoot, 'slotchange', (e) => this.slotChanged(e.target));
      this.onConnect();
      this.requestUpdate('*');
    }

    disconnectedCallback() {
      this.#abort?.abort();
      this.#abort = null;
      this.onDisconnect();
    }

    attributeChangedCallback(name, oldValue, value) {
      if (oldValue === value) return;
      this.attributeChanged(name, oldValue, value);
      this.requestUpdate(name);
    }

    /** Propriétés posées avant la définition de l'élément : réappliquées via les setters. */
    upgradeProperties() {
      for (const prop of this.constructor.upgradeProperties || []) {
        if (Object.prototype.hasOwnProperty.call(this, prop)) {
          const value = this[prop];
          delete this[prop];
          this[prop] = value;
        }
      }
    }

    /** Ajoute un écouteur retiré automatiquement au disconnect. */
    listen(target, type, handler, options = {}) {
      target.addEventListener(type, handler, { ...options, signal: this.#abort.signal });
    }

    requestUpdate(reason = '*') {
      this.#changed.add(reason);
      if (this.#pending) return;
      this.#pending = true;
      queueMicrotask(() => {
        this.#pending = false;
        if (!this.isConnected) return;
        const changed = this.#changed;
        this.#changed = new Set();
        this.update(changed);
      });
    }

    setState(name, on) {
      try {
        if (on) this.internals.states.add(name);
        else this.internals.states.delete(name);
      } catch {
        /* CustomStateSet indisponible */
      }
    }

    hasState(name) {
      try {
        return this.internals.states.has(name);
      } catch {
        return false;
      }
    }

    emit(type, detail = null) {
      return this.dispatchEvent(
        new CustomEvent(type, { detail, bubbles: true, composed: true, cancelable: true }),
      );
    }

    // Points d'extension
    build() {}
    onConnect() {}
    onDisconnect() {}
    attributeChanged() {}
    slotChanged() {}
    update() {}
  }

  /** Contrôle de formulaire : valeur, validité, reset, état désactivé hérité d'un fieldset. */
  class BaseFormElement extends BaseElement {
    static formAssociated = true;
    #fieldsetDisabled = false;

    get form() {
      return this.internals.form;
    }
    get name() {
      return this.getAttribute('name') || '';
    }
    set name(v) {
      this.setAttribute('name', v);
    }
    get required() {
      return this.hasAttribute('required');
    }
    set required(v) {
      this.toggleAttribute('required', !!v);
    }
    get disabled() {
      return this.hasAttribute('disabled');
    }
    set disabled(v) {
      this.toggleAttribute('disabled', !!v);
    }
    get effectivelyDisabled() {
      return this.disabled || this.#fieldsetDisabled;
    }
    get validity() {
      return this.internals.validity;
    }
    get validationMessage() {
      return this.internals.validationMessage;
    }
    get willValidate() {
      return this.internals.willValidate;
    }
    checkValidity() {
      return this.internals.checkValidity();
    }
    reportValidity() {
      this.beforeValidate();
      return this.internals.reportValidity();
    }
    setFormValue(value, state) {
      this.internals.setFormValue(value, state);
    }

    formDisabledCallback(disabled) {
      this.#fieldsetDisabled = disabled;
      this.requestUpdate('disabled');
    }
    formResetCallback() {
      this.onFormReset();
    }
    formStateRestoreCallback(state) {
      this.onFormRestore(state);
    }

    beforeValidate() {}
    onFormReset() {}
    onFormRestore() {}
  }
  BaseFormElement.observedAttributes = ['name', 'required', 'disabled'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Icônes (Lucide, ISC) — embarquées, aucune requête réseau
  // ════════════════════════════════════════════════════════════════════════════

  const ICONS = new Map(Object.entries({"loader-circle":"<path d=\"M21 12a9 9 0 1 1-6.219-8.56\" />","circle-check":"<circle cx=\"12\" cy=\"12\" r=\"10\" /><path d=\"m16 9-5.5 5.5L8 12\" />","circle-x":"<circle cx=\"12\" cy=\"12\" r=\"10\" /><path d=\"m15 9-6 6\" /><path d=\"m9 9 6 6\" />","circle-alert":"<circle cx=\"12\" cy=\"12\" r=\"10\" /><line x1=\"12\" x2=\"12\" y1=\"8\" y2=\"12\" /><line x1=\"12\" x2=\"12.01\" y1=\"16\" y2=\"16\" />","triangle-alert":"<path d=\"m21.73 18-8-14a2 2 0 0 0-3.48 0l-8 14A2 2 0 0 0 4 21h16a2 2 0 0 0 1.73-3\" /><path d=\"M12 9v4\" /><path d=\"M12 17h.01\" />","info":"<circle cx=\"12\" cy=\"12\" r=\"10\" /><path d=\"M12 16v-4\" /><path d=\"M12 8h.01\" />","search":"<path d=\"m21 21-4.34-4.34\" /><circle cx=\"11\" cy=\"11\" r=\"8\" />","x":"<path d=\"M18 6 6 18\" /><path d=\"m6 6 12 12\" />","eye":"<path d=\"M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0\" /><circle cx=\"12\" cy=\"12\" r=\"3\" />","eye-off":"<path d=\"M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49\" /><path d=\"M14.084 14.158a3 3 0 0 1-4.242-4.242\" /><path d=\"M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143\" /><path d=\"m2 2 20 20\" />","mail":"<path d=\"m22 7-8.991 5.727a2 2 0 0 1-2.009 0L2 7\" /><rect x=\"2\" y=\"4\" width=\"20\" height=\"16\" rx=\"2\" />","phone":"<path d=\"M13.832 16.568a1 1 0 0 0 1.213-.303l.355-.465A2 2 0 0 1 17 15h3a2 2 0 0 1 2 2v3a2 2 0 0 1-2 2A18 18 0 0 1 2 4a2 2 0 0 1 2-2h3a2 2 0 0 1 2 2v3a2 2 0 0 1-.8 1.6l-.468.351a1 1 0 0 0-.292 1.233 14 14 0 0 0 6.392 6.384\" />","link":"<path d=\"M10 13a5 5 0 0 0 7.54.54l3-3a5 5 0 0 0-7.07-7.07l-1.72 1.71\" /><path d=\"M14 11a5 5 0 0 0-7.54-.54l-3 3a5 5 0 0 0 7.07 7.07l1.71-1.71\" />","calendar":"<path d=\"M8 2v3\" /><path d=\"M16 2v3\" /><rect x=\"3\" y=\"3\" width=\"18\" height=\"18\" rx=\"2\" /><path d=\"M3 9h18\" />","clock":"<circle cx=\"12\" cy=\"12\" r=\"10\" /><path d=\"M12 6v6l4 2\" />","chevron-down":"<path d=\"m6 9 6 6 6-6\" />","check":"<path d=\"M20 6 9 17l-5-5\" />","image-off":"<line x1=\"2\" x2=\"22\" y1=\"2\" y2=\"22\" /><path d=\"M10.41 10.41a2 2 0 1 1-2.83-2.83\" /><line x1=\"13.5\" x2=\"6\" y1=\"13.5\" y2=\"21\" /><line x1=\"18\" x2=\"21\" y1=\"12\" y2=\"15\" /><path d=\"M3.59 3.59A1.99 1.99 0 0 0 3 5v14a2 2 0 0 0 2 2h14c.55 0 1.052-.22 1.41-.59\" /><path d=\"M21 15V5a2 2 0 0 0-2-2H9\" />","minus":"<path d=\"M5 12h14\" />","plus":"<path d=\"M5 12h14\" /><path d=\"M12 5v14\" />","send":"<path d=\"M14.536 21.686a.5.5 0 0 0 .937-.024l6.5-19a.496.496 0 0 0-.635-.635l-19 6.5a.5.5 0 0 0-.024.937l7.93 3.18a2 2 0 0 1 1.112 1.11z\" /><path d=\"m21.854 2.147-10.94 10.939\" />","user":"<path d=\"M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2\" /><circle cx=\"12\" cy=\"7\" r=\"4\" />","trash-2":"<path d=\"M10 11v6\" /><path d=\"M14 11v6\" /><path d=\"M19 6v14a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6\" /><path d=\"M3 6h18\" /><path d=\"M8 6V4a2 2 0 0 1 2-2h4a2 2 0 0 1 2 2v2\" />","arrow-right":"<path d=\"M5 12h14\" /><path d=\"m12 5 7 7-7 7\" />","heart":"<path d=\"M2 9.5a5.5 5.5 0 0 1 9.591-3.676.56.56 0 0 0 .818 0A5.49 5.49 0 0 1 22 9.5c0 2.29-1.5 4-3 5.5l-5.492 5.313a2 2 0 0 1-3 .019L5 15c-1.5-1.5-3-3.2-3-5.5\" />","bell":"<path d=\"M10.268 21a2 2 0 0 0 3.464 0\" /><path d=\"M3.262 15.326A1 1 0 0 0 4 17h16a1 1 0 0 0 .74-1.673C19.41 13.956 18 12.499 18 8A6 6 0 0 0 6 8c0 4.499-1.411 5.956-2.738 7.326\" />","settings":"<path d=\"M9.671 4.136a2.34 2.34 0 0 1 4.659 0 2.34 2.34 0 0 0 3.319 1.915 2.34 2.34 0 0 1 2.33 4.033 2.34 2.34 0 0 0 0 3.831 2.34 2.34 0 0 1-2.33 4.033 2.34 2.34 0 0 0-3.319 1.915 2.34 2.34 0 0 1-4.659 0 2.34 2.34 0 0 0-3.32-1.915 2.34 2.34 0 0 1-2.33-4.033 2.34 2.34 0 0 0 0-3.831A2.34 2.34 0 0 1 6.35 6.051a2.34 2.34 0 0 0 3.319-1.915\" /><circle cx=\"12\" cy=\"12\" r=\"3\" />","download":"<path d=\"M12 15V3\" /><path d=\"M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4\" /><path d=\"m7 10 5 5 5-5\" />","pencil":"<path d=\"M21.174 6.812a1 1 0 0 0-3.986-3.987L3.842 16.174a2 2 0 0 0-.5.83l-1.321 4.352a.5.5 0 0 0 .623.622l4.353-1.32a2 2 0 0 0 .83-.497z\" /><path d=\"m15 5 4 4\" />","leaf":"<path d=\"M11 20a10 10 0 0010-10 25.9 25.9 0 00-1.04-7.281 1 1 0 00-1.755-.325C15.833 5.5 13 5.5 9.8 6.1A7 7 0 0011 20\" /><path d=\"M2 21a5 5 0 012.911-4.544C7.613 15.212 8.351 15.24 11 13\" />","star":"<path d=\"M11.525 2.295a.53.53 0 0 1 .95 0l2.31 4.679a2.123 2.123 0 0 0 1.595 1.16l5.166.756a.53.53 0 0 1 .294.904l-3.736 3.638a2.123 2.123 0 0 0-.611 1.878l.882 5.14a.53.53 0 0 1-.771.56l-4.618-2.428a2.122 2.122 0 0 0-1.973 0L6.396 21.01a.53.53 0 0 1-.77-.56l.881-5.139a2.122 2.122 0 0 0-.611-1.879L2.16 9.795a.53.53 0 0 1 .294-.906l5.165-.755a2.122 2.122 0 0 0 1.597-1.16z\" />","globe":"<circle cx=\"12\" cy=\"12\" r=\"10\" /><path d=\"M12 2a14.5 14.5 0 0 0 0 20 14.5 14.5 0 0 0 0-20\" /><path d=\"M2 12h20\" />","lock":"<rect width=\"18\" height=\"11\" x=\"3\" y=\"11\" rx=\"2\" ry=\"2\" /><path d=\"M7 11V7a5 5 0 0 1 10 0v4\" />","circle-help":"<circle cx=\"12\" cy=\"12\" r=\"10\" /><path d=\"M9.09 9a3 3 0 0 1 5.83 1c0 2-3 3-3 3\" /><path d=\"M12 17h.01\" />","chevron-right":"<path d=\"m9 18 6-6-6-6\" />","chevron-left":"<path d=\"m15 18-6-6 6-6\" />","chevrons-left":"<path d=\"m11 17-5-5 5-5\" /><path d=\"m18 17-5-5 5-5\" />","chevrons-right":"<path d=\"m6 17 5-5-5-5\" /><path d=\"m13 17 5-5-5-5\" />","chevron-up":"<path d=\"m18 15-6-6-6 6\" />","menu":"<path d=\"M4 5h16\" /><path d=\"M4 12h16\" /><path d=\"M4 19h16\" />","cloud-upload":"<path d=\"M12 13v8\" /><path d=\"M4 14.899A7 7 0 1 1 15.71 8h1.79a4.5 4.5 0 0 1 2.5 8.242\" /><path d=\"m8 17 4-4 4 4\" />","file":"<path d=\"M6 22a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h8a2.4 2.4 0 0 1 1.704.706l3.588 3.588A2.4 2.4 0 0 1 20 8v12a2 2 0 0 1-2 2z\" /><path d=\"M14 2v5a1 1 0 0 0 1 1h5\" />","external-link":"<path d=\"M15 3h6v6\" /><path d=\"M10 14 21 3\" /><path d=\"M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6\" />","arrow-up":"<path d=\"m5 12 7-7 7 7\" /><path d=\"M12 19V5\" />","arrow-up-down":"<path d=\"m21 16-4 4-4-4\" /><path d=\"M17 20V4\" /><path d=\"m3 8 4-4 4 4\" /><path d=\"M7 4v16\" />","arrow-left":"<path d=\"m12 19-7-7 7-7\" /><path d=\"M19 12H5\" />","ellipsis":"<circle cx=\"12\" cy=\"12\" r=\"1\" /><circle cx=\"19\" cy=\"12\" r=\"1\" /><circle cx=\"5\" cy=\"12\" r=\"1\" />","ellipsis-vertical":"<circle cx=\"12\" cy=\"12\" r=\"1\" /><circle cx=\"12\" cy=\"5\" r=\"1\" /><circle cx=\"12\" cy=\"19\" r=\"1\" />","copy":"<rect width=\"14\" height=\"14\" x=\"8\" y=\"8\" rx=\"2\" ry=\"2\" /><path d=\"M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2\" />","filter":"<path d=\"M10 20a1 1 0 0 0 .553.895l2 1A1 1 0 0 0 14 21v-7a2 2 0 0 1 .517-1.341L21.74 4.67A1 1 0 0 0 21 3H3a1 1 0 0 0-.742 1.67l7.225 7.989A2 2 0 0 1 10 14z\" />","share-2":"<circle cx=\"18\" cy=\"5\" r=\"3\" /><circle cx=\"6\" cy=\"12\" r=\"3\" /><circle cx=\"18\" cy=\"19\" r=\"3\" /><line x1=\"8.59\" x2=\"15.42\" y1=\"13.51\" y2=\"17.49\" /><line x1=\"15.41\" x2=\"8.59\" y1=\"6.51\" y2=\"10.49\" />","quote":"<path d=\"M16 3a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2 1 1 0 0 1 1 1v1a2 2 0 0 1-2 2 1 1 0 0 0-1 1v2a1 1 0 0 0 1 1 6 6 0 0 0 6-6V5a2 2 0 0 0-2-2z\" /><path d=\"M5 3a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2 1 1 0 0 1 1 1v1a2 2 0 0 1-2 2 1 1 0 0 0-1 1v2a1 1 0 0 0 1 1 6 6 0 0 0 6-6V5a2 2 0 0 0-2-2z\" />","sun":"<circle cx=\"12\" cy=\"12\" r=\"4\" /><path d=\"M12 2v2\" /><path d=\"M12 20v2\" /><path d=\"m4.93 4.93 1.41 1.41\" /><path d=\"m17.66 17.66 1.41 1.41\" /><path d=\"M2 12h2\" /><path d=\"M20 12h2\" /><path d=\"m6.34 17.66-1.41 1.41\" /><path d=\"m19.07 4.93-1.41 1.41\" />","moon":"<path d=\"M20.985 12.486a9 9 0 1 1-9.473-9.472c.405-.022.617.46.402.803a6 6 0 0 0 8.268 8.268c.344-.215.825-.004.803.401\" />","monitor":"<rect width=\"20\" height=\"14\" x=\"2\" y=\"3\" rx=\"2\" /><line x1=\"8\" x2=\"16\" y1=\"21\" y2=\"21\" /><line x1=\"12\" x2=\"12\" y1=\"17\" y2=\"21\" />","house":"<path d=\"M15 21v-8a1 1 0 0 0-1-1h-4a1 1 0 0 0-1 1v8\" /><path d=\"M3 10a2 2 0 0 1 .709-1.528l7-6a2 2 0 0 1 2.582 0l7 6A2 2 0 0 1 21 10v9a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z\" />","log-out":"<path d=\"m16 17 5-5-5-5\" /><path d=\"M21 12H9\" /><path d=\"M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4\" />","bookmark":"<path d=\"M17 3a2 2 0 0 1 2 2v15a1 1 0 0 1-1.496.868l-4.512-2.578a2 2 0 0 0-1.984 0l-4.512 2.578A1 1 0 0 1 5 20V5a2 2 0 0 1 2-2z\" />","map-pin":"<path d=\"M20 10c0 4.993-5.539 10.193-7.399 11.799a1 1 0 0 1-1.202 0C9.539 20.193 4 14.993 4 10a8 8 0 0 1 16 0\" /><circle cx=\"12\" cy=\"10\" r=\"3\" />","refresh-cw":"<path d=\"M3 12a9 9 0 0 1 9-9 9.75 9.75 0 0 1 6.74 2.74L21 8\" /><path d=\"M21 3v5h-5\" /><path d=\"M21 12a9 9 0 0 1-9 9 9.75 9.75 0 0 1-6.74-2.74L3 16\" /><path d=\"M8 16H3v5\" />","layout-grid":"<rect width=\"7\" height=\"7\" x=\"3\" y=\"3\" rx=\"1\" /><rect width=\"7\" height=\"7\" x=\"14\" y=\"3\" rx=\"1\" /><rect width=\"7\" height=\"7\" x=\"14\" y=\"14\" rx=\"1\" /><rect width=\"7\" height=\"7\" x=\"3\" y=\"14\" rx=\"1\" />","code":"<path d=\"m16 18 6-6-6-6\" /><path d=\"m8 6-6 6 6 6\" />","terminal":"<path d=\"M12 19h8\" /><path d=\"m4 17 6-6-6-6\" />"}));
  const LUCIDE_ATTRS =
    'viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"';
  const warnedIcons = new Set();

  function iconMarkup(name) {
    const source = ICONS.get(name);
    if (source === undefined) return null;
    return source.trimStart().startsWith('<svg') ? source : `<svg ${LUCIDE_ATTRS}>${source}</svg>`;
  }

  /**
   * Enregistre des icônes : nom → SVG complet, ou contenu intérieur d'un SVG Lucide 24×24.
   * Le balisage est considéré comme fiable (il vient du code, jamais d'un attribut).
   */
  function registerIcons(icons) {
    for (const [name, svg] of Object.entries(icons)) ICONS.set(name, svg);
    for (const el of document.querySelectorAll('rds-icon')) el.requestUpdate('icons');
  }

  const ICON_CSS = `
:host {
  --_size: var(--ds-icon-size, 1.5em);
  display: inline-flex; flex: none; align-items: center; justify-content: center;
  width: var(--_size); height: var(--_size); color: inherit; line-height: 0;
}
:host([size='sm']) { --_size: 1em; }
:host([size='md']) { --_size: 1.5em; }
:host([size='lg']) { --_size: 2em; }
svg { width: 100%; height: 100%; }
@media (forced-colors: active) { svg { stroke: CanvasText; } }`;

  /** Icône SVG par nom. Décorative sans `label`. */
  class RotomecaIcon extends BaseElement {
    static styles = ICON_CSS;
    #rendered = null;

    update() {
      const name = this.name;
      if (name !== this.#rendered) {
        this.#rendered = name;
        const markup = name ? iconMarkup(name) : '';
        if (markup === null) {
          this.renderRoot.innerHTML = '';
          if (!warnedIcons.has(name)) {
            warnedIcons.add(name);
            console.warn(`[rds-icon] Icône inconnue « ${name} » : l'enregistrer avec Rotomeca.registerIcons().`);
          }
        } else {
          this.renderRoot.innerHTML = markup;
          const svg = this.renderRoot.querySelector('svg');
          if (svg) {
            svg.removeAttribute('width');
            svg.removeAttribute('height');
            svg.setAttribute('aria-hidden', 'true');
            svg.setAttribute('focusable', 'false');
          }
        }
      }
      const size = this.size;
      if (!['sm', 'md', 'lg', ''].includes(size)) this.style.setProperty('--_size', size);
      else this.style.removeProperty('--_size');
      if (this.label) {
        this.internals.role = 'img';
        this.internals.ariaLabel = this.label;
        this.removeAttribute('aria-hidden');
      } else {
        this.internals.role = null;
        this.internals.ariaLabel = null;
        this.setAttribute('aria-hidden', 'true');
      }
    }
    attributeChanged(name) {
      if (name === 'name') this.#rendered = null;
    }
  }
  defineAttrs(RotomecaIcon, {
    name: ['name', 'string', ''],
    size: ['size', 'string', ''],
    label: ['label', 'string', ''],
  });
  RotomecaIcon.prototype.requestUpdate = function (reason) {
    if (reason === 'icons') this.attributeChanged('name');
    return BaseElement.prototype.requestUpdate.call(this, reason);
  };

  // ════════════════════════════════════════════════════════════════════════════
  //  Boutons
  // ════════════════════════════════════════════════════════════════════════════

  const BUTTON_VARIANTS = ['primary', 'secondary', 'tertiary', 'warning', 'danger', 'success'];

  const BUTTON_CSS = `
:host { display: inline-flex; vertical-align: middle; -webkit-tap-highlight-color: transparent; }
button {
  --_bg: var(--ds-background-action-primary);
  --_bg-hover: var(--ds-background-action-primary-hover);
  --_bg-active: var(--ds-background-action-primary-active);
  --_txt: var(--ds-text-action-primary);
  --_border: transparent;
  --_current-bg: var(--_bg);
  --_h: 2.5rem;

  position: relative;
  display: inline-flex; align-items: center; justify-content: center;
  gap: var(--_gap, var(--ds-space-2, 0.5rem));
  width: 100%;
  min-width: var(--_h); min-height: var(--_h);
  padding: 0.5rem var(--ds-space-4, 1rem);
  font: inherit; font-weight: 600; font-size: 0.9375rem; line-height: 1.25;
  white-space: nowrap; text-decoration: none;
  color: var(--_txt);
  background-color: var(--_current-bg);
  border: 2px solid var(--_border);
  border-radius: var(--_radius, var(--ds-button-radius, 5px));
  cursor: pointer; user-select: none; overflow: hidden; isolation: isolate;
  outline: 3px solid transparent; outline-offset: 0;
  transition:
    background-color var(--_d-instant) var(--_ease),
    color var(--_d-instant) var(--_ease),
    border-color var(--_d-instant) var(--_ease),
    transform var(--_d-short) var(--_ease-pop),
    box-shadow var(--_d-medium) var(--_ease),
    outline-offset var(--_d-short) var(--_ease),
    outline-color var(--_d-short) var(--_ease);
}
button:hover { --_current-bg: var(--_bg-hover); }
/* Ambiance Programmation : lueur et balayage lumineux sur les boutons pleins. */
button:not([data-variant='secondary']):not([data-variant='tertiary']):hover:not(:disabled):not([aria-busy='true']),
button:not([data-variant='secondary']):not([data-variant='tertiary']):focus-visible {
  box-shadow: 0 6px calc(var(--_fx-glow) * 20px) calc(var(--_fx-glow) * -6px) color-mix(in srgb, var(--_bg) calc(var(--_fx-glow) * 70%), transparent);
}
button::after {
  content: ''; position: absolute; inset: 0; z-index: -1; pointer-events: none;
  background: linear-gradient(105deg, transparent 30%, rgba(255, 255, 255, 0.38) 50%, transparent 70%);
  opacity: var(--_fx-sweep); transform: translateX(-120%);
}
button[data-variant='secondary']::after, button[data-variant='tertiary']::after { display: none; }
button:hover:not(:disabled)::after { transform: translateX(120%); transition: transform calc(var(--_fx-sweep) * 700ms) var(--_ease); }
.label, rds-icon, slot { position: relative; z-index: 1; }
button:active { --_current-bg: var(--_bg-active); transform: scale(0.97); }
button:focus-visible { outline-color: var(--ds-focus-ring-color); outline-offset: 2px; }
button:disabled, button[aria-busy='true'] { opacity: var(--ds-opacity-disabled, 0.55); }
button:disabled { cursor: not-allowed; --_current-bg: var(--_bg); transform: none; }
button[aria-busy='true'] { --_current-bg: var(--_bg); cursor: progress; transform: none; }

button[data-variant='secondary'] {
  --_bg: var(--ds-background-action-secondary);
  --_bg-hover: var(--ds-background-action-secondary-hover);
  --_bg-active: var(--ds-background-action-secondary-active);
  --_txt: var(--ds-text-action-secondary-button);
  --_border: currentColor;
}
button[data-variant='tertiary'] {
  --_bg: transparent;
  --_bg-hover: var(--ds-background-action-tertiary-hover);
  --_bg-active: var(--ds-background-action-tertiary-active);
  --_txt: var(--ds-text-action-tertiary);
}
${['warning', 'danger', 'success'].map((v) => `
button[data-variant='${v}'] {
  --_bg: var(--ds-background-action-${v});
  --_bg-hover: var(--ds-background-action-${v}-hover);
  --_bg-active: var(--ds-background-action-${v}-active);
  --_txt: var(--ds-text-action-${v});
}`).join('')}

:host([size='sm']) button { --_h: 2rem; padding: 0.25rem 0.75rem; font-size: 0.875rem; }
:host([size='lg']) button { --_h: 3rem; padding: 0.75rem 1.5rem; font-size: 1rem; }
:host([rounded]) button { border-radius: var(--ds-radius-full, 999px); }
:host(:state(icon-only)) button { gap: 0; padding: 0; width: var(--_h); }

rds-icon { --ds-icon-size: 1.25em; }
#spinner { animation: rds-spin 0.9s linear infinite; }
.label { display: inline-flex; align-items: center; }
:host(:state(icon-only)) .label { display: none; }
@keyframes rds-spin { to { transform: rotate(360deg); } }

/* Bouton icône bascule : état sélectionné */
:host(:state(selected)) button[data-variant='tertiary'] {
  --_bg: var(--ds-background-surface-strong);
  --_bg-hover: var(--ds-background-action-tertiary-active);
}
@media (prefers-reduced-motion: reduce) { #spinner { animation: none; } button:active { transform: none; } }
@media (forced-colors: active) { button { border-color: ButtonText; } }`;

  const BUTTON_TEMPLATE = `
<button id="button" part="button" type="button">
  <slot name="icon-before"><rds-icon id="icon-before" hidden></rds-icon></slot>
  <rds-icon id="spinner" name="loader-circle" hidden></rds-icon>
  <span class="label"><slot id="text"></slot></span>
  <slot name="icon-after"><rds-icon id="icon-after" hidden></rds-icon></slot>
</button>`;

  /**
   * Bouton : vrai `<button>` natif dans le Shadow DOM, focus délégué, soumission du formulaire parent.
   * `loading` bloque le clic sans perdre le focus (`aria-busy` / `aria-disabled`).
   */
  class RotomecaButton extends BaseElement {
    static styles = BUTTON_CSS;
    static template = BUTTON_TEMPLATE;
    static shadowOptions = { mode: 'open', delegatesFocus: true };
    static formAssociated = true;
    /** Variante imposée par une sous-classe (`null` : attribut `variant`). */
    static fixedVariant = null;
    #warned = false;

    get resolvedVariant() {
      const fixed = this.constructor.fixedVariant;
      if (fixed) return fixed;
      const v = this.variant;
      return BUTTON_VARIANTS.includes(v) ? v : 'primary';
    }
    get #button() {
      return this.$('#button');
    }

    onConnect() {
      this.listen(this.renderRoot, 'click', (e) => this.#onClick(e));
    }

    update() {
      const button = this.#button;
      button.dataset.variant = this.resolvedVariant;
      button.disabled = this.disabled;
      if (this.label) button.setAttribute('aria-label', this.label);
      else button.removeAttribute('aria-label');
      if (this.loading) {
        button.setAttribute('aria-busy', 'true');
        button.setAttribute('aria-disabled', 'true');
      } else {
        button.removeAttribute('aria-busy');
        button.removeAttribute('aria-disabled');
      }
      this.$('#spinner').hidden = !this.loading;
      const [before, after] = this.resolveIcons();
      this.#syncIcon('icon-before', this.loading ? '' : before);
      this.#syncIcon('icon-after', this.loading ? '' : after);
      if (this.iconGap) this.style.setProperty('--_gap', this.iconGap);
      else this.style.removeProperty('--_gap');
      this.afterButtonUpdate(button);
      this.#updateIconOnly();
    }

    /** Icônes [avant, après] — surchargé par `rds-icon-button`. */
    resolveIcons() {
      return [this.iconBefore, this.iconAfter];
    }
    afterButtonUpdate() {}

    slotChanged(slot) {
      if (slot.id === 'text') this.#updateIconOnly();
    }

    #syncIcon(id, name) {
      const icon = this.$('#' + id);
      icon.hidden = !name;
      if (name) icon.setAttribute('name', name);
      else icon.removeAttribute('name');
    }

    #updateIconOnly() {
      const [before, after] = this.resolveIcons();
      const iconOnly = !hasContent(this.$('#text')) && (this.loading || !!before || !!after);
      this.setState('icon-only', iconOnly);
      // Pendant le parsing, le texte n'est pas encore là : l'avertissement attend la fin du chargement.
      if (iconOnly && !this.label && !this.#warned) {
        const check = () => {
          const [b, a] = this.resolveIcons();
          if (!this.label && !hasContent(this.$('#text')) && (b || a) && !this.#warned) {
            this.#warned = true;
            console.warn('[rds-button] Un bouton icône seul doit avoir un attribut `label`.', this);
          }
        };
        if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', () => queueMicrotask(check), { once: true });
        else queueMicrotask(check);
      }
    }

    #onClick(event) {
      if (this.disabled || this.loading) {
        event.preventDefault();
        event.stopImmediatePropagation();
        return;
      }
      const form = this.internals.form;
      if (this.type === 'submit') form?.requestSubmit();
      else if (this.type === 'reset') form?.reset();
      this.onActivate(event);
    }
    onActivate() {}

    focus(options) {
      this.#button.focus(options);
    }
  }
  defineAttrs(RotomecaButton, {
    variant: ['variant', 'string', 'primary'],
    size: ['size', 'string', 'md'],
    rounded: ['rounded', 'boolean'],
    disabled: ['disabled', 'boolean'],
    loading: ['loading', 'boolean'],
    type: ['type', 'string', 'button'],
    label: ['label', 'string', ''],
    iconBefore: ['icon-before', 'string', ''],
    iconAfter: ['icon-after', 'string', ''],
    iconGap: ['icon-gap', 'string', ''],
  });

  class RotomecaPrimaryButton extends RotomecaButton { static fixedVariant = 'primary'; }
  class RotomecaSecondaryButton extends RotomecaButton { static fixedVariant = 'secondary'; }
  class RotomecaTertiaryButton extends RotomecaButton { static fixedVariant = 'tertiary'; }
  class RotomecaDangerButton extends RotomecaButton { static fixedVariant = 'danger'; }

  /**
   * Bouton icône : carré ou rond (défaut), `tertiary` par défaut, `label` obligatoire.
   * Avec `toggle`, devient un bouton bascule (`aria-pressed`, attribut `selected`).
   */
  class RotomecaIconButton extends RotomecaButton {
    get resolvedVariant() {
      const v = this.getAttribute('variant');
      return BUTTON_VARIANTS.includes(v) ? v : 'tertiary';
    }
    connectedCallback() {
      if (!this.hasAttribute('rounded') && !this.hasAttribute('square')) this.toggleAttribute('rounded', true);
      super.connectedCallback();
    }
    resolveIcons() {
      const icon = this.toggle && this.selected && this.selectedIcon ? this.selectedIcon : this.icon;
      return [icon, ''];
    }
    afterButtonUpdate(button) {
      if (this.toggle) button.setAttribute('aria-pressed', String(this.selected));
      else button.removeAttribute('aria-pressed');
      this.setState('selected', this.toggle && this.selected);
    }
    onActivate() {
      if (!this.toggle) return;
      this.selected = !this.selected;
      this.emit('rds-icon-button:toggle', { selected: this.selected });
    }
  }
  defineAttrs(RotomecaIconButton, {
    icon: ['icon', 'string', ''],
    selectedIcon: ['selected-icon', 'string', ''],
    toggle: ['toggle', 'boolean'],
    selected: ['selected', 'boolean'],
    square: ['square', 'boolean'],
  });

  // ════════════════════════════════════════════════════════════════════════════
  //  Badge
  // ════════════════════════════════════════════════════════════════════════════

  const TONES = ['neutral', 'brand', 'accent', 'success', 'warning', 'danger'];

  const BADGE_CSS = `
:host { display: inline-flex; vertical-align: middle; }
.badge {
  --_bg: var(--ds-background-tone-neutral);
  --_fg: var(--ds-text-tone-neutral);
  display: inline-flex; align-items: center; gap: var(--ds-space-1, 0.25rem);
  min-height: 1.5rem; min-width: 1.5rem;
  padding: 0.125rem 0.625rem;
  font: inherit; font-size: 0.75rem; font-weight: 600; line-height: 1rem; letter-spacing: 0.01em;
  white-space: nowrap; justify-content: center;
  color: var(--_fg); background: var(--_bg);
  border-radius: var(--ds-radius-full, 999px);
  font-variant-numeric: tabular-nums;
  transition: background-color var(--_d-short) var(--_ease), color var(--_d-short) var(--_ease);
}
${TONES.map((t) => `
.badge[data-tone='${t}'] { --_bg: var(--ds-background-tone-${t}); --_fg: var(--ds-text-tone-${t}); }
.badge[data-tone='${t}'][data-appearance='bold'] { --_bg: var(--ds-background-tone-${t}-bold); --_fg: var(--ds-text-tone-${t}-bold); }`).join('')}
:host([size='sm']) .badge { min-height: 1.25rem; min-width: 1.25rem; padding: 0 0.5rem; font-size: 0.6875rem; }
:host(:state(count)) .badge { padding-inline: 0.375rem; }
.dot { display: none; position: relative; width: 0.5rem; height: 0.5rem; border-radius: 50%; background: currentColor; }
.dot::after { content: ''; position: absolute; inset: 0; border-radius: 50%; background: currentColor; opacity: 0; animation: rds-pulse calc(var(--_fx-pulse) * 1.6s) var(--_ease) infinite; }
@keyframes rds-pulse { 0% { opacity: 0.7; transform: scale(1); } 100% { opacity: 0; transform: scale(2.8); } }
:host([dot]) .dot { display: inline-block; }
rds-icon { --ds-icon-size: 0.875rem; }
@media (forced-colors: active) { .badge { border: 1px solid CanvasText; } }`;

  /** Badge : statut, catégorie ou compteur. */
  class RotomecaBadge extends BaseElement {
    static styles = BADGE_CSS;
    static template = `<span class="badge" part="badge"><span class="dot"></span><rds-icon id="icon" hidden></rds-icon><span id="count" hidden></span><slot id="text"></slot></span>`;
    #lastCount = null;

    update() {
      const badge = this.$('.badge');
      badge.dataset.tone = TONES.includes(this.tone) ? this.tone : 'neutral';
      badge.dataset.appearance = this.appearance === 'bold' ? 'bold' : 'subtle';
      const icon = this.$('#icon');
      icon.hidden = !this.icon;
      if (this.icon) icon.setAttribute('name', this.icon);

      const countEl = this.$('#count');
      const hasCount = this.hasAttribute('count');
      this.setState('count', hasCount);
      countEl.hidden = !hasCount;
      this.$('#text').hidden = hasCount;
      if (hasCount) {
        const n = Math.max(0, Math.floor(this.count));
        const max = this.max;
        const text = n > max ? `${max}+` : String(n);
        countEl.textContent = text;
        if (this.#lastCount !== null && this.#lastCount !== text && !reducedMotion()) {
          badge.animate(
            [{ transform: 'scale(0.7)' }, { transform: 'scale(1.08)' }, { transform: 'scale(1)' }],
            { duration: 300, easing: 'cubic-bezier(0.05, 0.7, 0.1, 1)' },
          );
        }
        this.#lastCount = text;
      }
    }
  }
  defineAttrs(RotomecaBadge, {
    tone: ['tone', 'string', 'neutral'],
    appearance: ['appearance', 'string', 'subtle'],
    size: ['size', 'string', 'md'],
    icon: ['icon', 'string', ''],
    dot: ['dot', 'boolean'],
    count: ['count', 'number', 0],
    max: ['max', 'number', 99],
  });

  // ════════════════════════════════════════════════════════════════════════════
  //  Message (texte d'aide / de validation)
  // ════════════════════════════════════════════════════════════════════════════

  const MESSAGE_ICONS = { info: 'info', success: 'circle-check', warning: 'triangle-alert', error: 'circle-alert' };

  const MESSAGE_CSS = `
:host { display: block; }
:host(:state(empty)) { display: none; }
.helper {
  --_fg: var(--ds-text-muted);
  display: flex; align-items: flex-start; gap: var(--ds-space-1-5, 0.375rem);
  font: inherit; font-size: 0.875rem; line-height: 1.25rem;
  color: var(--_fg);
  transition: color var(--_d-short) var(--_ease);
}
.helper[data-state='success'] { --_fg: var(--ds-text-success); }
.helper[data-state='warning'] { --_fg: var(--ds-text-warning); }
.helper[data-state='error'] { --_fg: var(--ds-text-danger); }
rds-icon { --ds-icon-size: 1rem; margin-top: 0.125rem; }
.text { min-width: 0; }`;

  /** Texte d'aide ou de validation, avec icône d'état et apparition douce. */
  class RotomecaMessage extends BaseElement {
    static styles = MESSAGE_CSS;
    static template = `<div class="helper" part="message"><rds-icon id="icon" hidden></rds-icon><span class="text" id="live"><slot id="text"></slot></span></div>`;
    #signature = '';

    update() {
      const state = MESSAGE_ICONS[this.state] ? this.state : 'default';
      const helper = this.$('.helper');
      helper.dataset.state = state;
      const iconName = this.icon || MESSAGE_ICONS[state] || '';
      const icon = this.$('#icon');
      icon.hidden = !iconName;
      if (iconName) icon.setAttribute('name', iconName);
      // Un message d'erreur est annoncé ; les autres le sont poliment.
      const live = this.$('#live');
      live.setAttribute('aria-live', state === 'error' ? 'assertive' : 'polite');
      this.#refresh();
    }

    slotChanged() {
      this.#refresh();
    }

    #refresh() {
      const slot = this.$('#text');
      const empty = !hasContent(slot);
      this.setState('empty', empty);
      const text = slot.assignedNodes({ flatten: true }).map((n) => n.textContent).join('').trim();
      const signature = `${this.state}|${text}`;
      if (!empty && signature !== this.#signature && !reducedMotion()) {
        this.$('.helper').animate(
          [{ opacity: 0, transform: 'translateY(-4px)' }, { opacity: 1, transform: 'none' }],
          { duration: 200, easing: 'cubic-bezier(0.05, 0.7, 0.1, 1)' },
        );
      }
      this.#signature = empty ? '' : signature;
    }
  }
  defineAttrs(RotomecaMessage, {
    state: ['state', 'string', ''],
    icon: ['icon', 'string', ''],
  });

  // ════════════════════════════════════════════════════════════════════════════
  //  Placeholder (squelette de chargement)
  // ════════════════════════════════════════════════════════════════════════════

  const PLACEHOLDER_CSS = `
:host { display: block; --_w: 100%; --_h: 1rem; }
.wrap { display: flex; flex-direction: column; gap: 0.5rem; width: var(--_w); }
.bone {
  position: relative; overflow: hidden;
  height: var(--_h); width: 100%;
  background: var(--ds-background-placeholder);
  border-radius: var(--ds-radius-xs, 0.25rem);
  isolation: isolate;
}
.bone::after {
  content: ''; position: absolute; inset: 0;
  background: linear-gradient(90deg, transparent 0%, var(--ds-background-placeholder-shine) 50%, transparent 100%);
  transform: translateX(-100%);
  animation: rds-shine var(--ds-duration-loop, 1500ms) var(--_ease) infinite;
}
:host([shape='text']) .bone { height: 0.75em; border-radius: var(--ds-radius-full, 999px); }
:host([shape='text']) .bone:last-child:not(:first-child) { width: 60%; }
:host([shape='circle']) .wrap { width: var(--_h); }
:host([shape='circle']) .bone { border-radius: 50%; aspect-ratio: 1; }
:host([shape='pill']) .bone { border-radius: var(--ds-radius-full, 999px); }
:host([shape='rect']) .bone { border-radius: var(--ds-radius-lg, 1rem); }
@keyframes rds-shine { to { transform: translateX(100%); } }
@media (prefers-reduced-motion: reduce) { .bone::after { animation: none; opacity: 0; } }
@media (forced-colors: active) { .bone { border: 1px solid CanvasText; } }`;

  /** Squelette de chargement : réserve la place du contenu à venir. */
  class RotomecaPlaceholder extends BaseElement {
    static styles = PLACEHOLDER_CSS;
    static template = `<div class="wrap" part="placeholder"></div><span class="sr-only" id="sr"></span>`;

    update() {
      const shape = this.shape;
      const lines = shape === 'text' ? Math.max(1, Math.min(12, this.lines)) : 1;
      const wrap = this.$('.wrap');
      if (wrap.childElementCount !== lines) {
        wrap.replaceChildren(...Array.from({ length: lines }, () => {
          const b = document.createElement('span');
          b.className = 'bone';
          return b;
        }));
      }
      this.style.setProperty('--_w', this.width || '100%');
      const h = this.height || (shape === 'circle' ? '3rem' : shape === 'rect' ? '8rem' : '1rem');
      this.style.setProperty('--_h', h);
      if (this.label) {
        this.$('#sr').textContent = this.label;
        this.internals.role = 'status';
        this.removeAttribute('aria-hidden');
      } else {
        this.$('#sr').textContent = '';
        this.internals.role = null;
        this.setAttribute('aria-hidden', 'true');
      }
    }
  }
  defineAttrs(RotomecaPlaceholder, {
    shape: ['shape', 'string', 'text'],
    lines: ['lines', 'number', 1],
    width: ['width', 'string', ''],
    height: ['height', 'string', ''],
    label: ['label', 'string', ''],
  });

  // ════════════════════════════════════════════════════════════════════════════
  //  Picture
  // ════════════════════════════════════════════════════════════════════════════

  const PICTURE_CSS = `
:host { display: block; }
figure { margin: 0; }
.frame {
  position: relative; overflow: hidden;
  aspect-ratio: var(--_ratio, auto);
  border-radius: var(--_radius, 0);
  background: var(--ds-background-placeholder);
  isolation: isolate;
}
:host([rounded]) { --_radius: var(--ds-radius-lg, 1rem); }
:host([circle]) { --_radius: 50%; --_ratio: 1; }
img {
  display: block; width: 100%; height: 100%;
  object-fit: var(--_fit, cover);
  opacity: 0; transform: scale(1.02);
  transition: opacity var(--_d-long) var(--_ease), transform 600ms var(--_ease);
}
.frame::after {
  content: ''; position: absolute; inset: 0;
  background: linear-gradient(90deg, transparent, var(--ds-background-placeholder-shine), transparent);
  transform: translateX(-100%);
  animation: rds-shine var(--ds-duration-loop, 1500ms) var(--_ease) infinite;
  transition: opacity var(--_d-long) var(--_ease);
  pointer-events: none;
}
:host(:state(loaded)) img { opacity: 1; transform: none; }
:host(:state(loaded)) .frame, :host(:state(error)) .frame { background: transparent; }
:host(:state(loaded)) .frame::after, :host(:state(error)) .frame::after { opacity: 0; animation: none; }
:host(:state(error)) .frame { background: var(--ds-background-surface-variant); }
.fallback {
  position: absolute; inset: 0; display: none;
  align-items: center; justify-content: center;
  color: var(--ds-text-muted);
}
:host(:state(error)) .fallback { display: flex; }
:host(:state(error)) img { display: none; }
figcaption { margin-top: var(--ds-space-2, 0.5rem); font-size: 0.875rem; line-height: 1.25rem; color: var(--ds-text-muted); }
:host(:not(:state(caption))) figcaption { display: none; }
@keyframes rds-shine { to { transform: translateX(100%); } }
@media (prefers-reduced-motion: reduce) { img { transform: none; } .frame::after { animation: none; opacity: 0; } }`;

  /** Image : ratio réservé, chargement différé, fondu à l'apparition, repli en cas d'erreur. */
  class RotomecaPicture extends BaseElement {
    static styles = PICTURE_CSS;
    static template = `
<figure part="figure">
  <div class="frame" part="frame">
    <img id="img" part="image" decoding="async" alt="" />
    <div class="fallback"><rds-icon id="fallback" name="image-off" size="2rem"></rds-icon></div>
  </div>
  <figcaption><slot name="caption" id="caption"></slot></figcaption>
</figure>`;
    #src = null;

    onConnect() {
      const img = this.$('#img');
      this.listen(img, 'load', () => {
        this.setState('error', false);
        this.setState('loaded', true);
        this.emit('rds-picture:load');
      });
      this.listen(img, 'error', () => {
        if (!img.getAttribute('src')) return;
        this.setState('loaded', false);
        this.setState('error', true);
        this.emit('rds-picture:error');
      });
    }

    update() {
      const img = this.$('#img');
      img.alt = this.alt;
      img.loading = this.loading === 'eager' ? 'eager' : 'lazy';
      for (const a of ['srcset', 'sizes', 'width', 'height']) {
        const v = this.getAttribute(a);
        if (v === null) img.removeAttribute(a);
        else img.setAttribute(a, v);
      }
      if (this.ratio) this.style.setProperty('--_ratio', this.ratio);
      else this.style.removeProperty('--_ratio');
      this.style.setProperty('--_fit', this.fit === 'contain' ? 'contain' : 'cover');
      this.$('#fallback').setAttribute('name', this.fallbackIcon || 'image-off');
      if (this.src !== this.#src) {
        this.#src = this.src;
        this.setState('loaded', false);
        this.setState('error', false);
        if (this.src) img.src = this.src;
        else img.removeAttribute('src');
        if (img.complete && img.naturalWidth > 0) this.setState('loaded', true);
      }
      this.setState('caption', hasContent(this.$('#caption')));
    }

    slotChanged() {
      this.setState('caption', hasContent(this.$('#caption')));
    }
  }
  defineAttrs(RotomecaPicture, {
    src: ['src', 'string', ''],
    alt: ['alt', 'string', ''],
    ratio: ['ratio', 'string', ''],
    fit: ['fit', 'string', 'cover'],
    loading: ['loading', 'string', 'lazy'],
    rounded: ['rounded', 'boolean'],
    circle: ['circle', 'boolean'],
    fallbackIcon: ['fallback-icon', 'string', ''],
  });
  RotomecaPicture.observedAttributes = [...RotomecaPicture.observedAttributes, 'srcset', 'sizes', 'width', 'height'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Date
  // ════════════════════════════════════════════════════════════════════════════

  const DateUtils = {
    DEFAULT_FORMAT: 'P',
    DEFAULT_LOCALE: 'fr',
    normalizeLocale(locale) {
      return String(locale || 'fr').replace('_', '-');
    },
    isValid(d) {
      return d instanceof Date && !Number.isNaN(d.getTime());
    },
    parseAuto(input) {
      const s = String(input).trim();
      if (s === 'now') return new Date();
      // AAAA-MM-JJ seul : date locale (évite le décalage UTC).
      const m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(s);
      if (m) return new Date(+m[1], +m[2] - 1, +m[3]);
      return new Date(s);
    },
    parse(input, format) {
      const tokens = [];
      const pattern = format.replace(/[.*+?^${}()|[\]\\]/g, '\\$&').replace(/yyyy|yy|MM|M|dd|d|HH|H|mm|m|ss|s/g, (t) => {
        tokens.push(t);
        return t.length === 4 ? '(\\d{4})' : '(\\d{1,2})';
      });
      const match = new RegExp('^' + pattern + '$').exec(String(input).trim());
      if (!match) return null;
      const p = { y: 1970, M: 1, d: 1, H: 0, m: 0, s: 0 };
      tokens.forEach((t, i) => {
        const v = Number(match[i + 1]);
        const k = t[0];
        if (k === 'y') p.y = t.length === 2 ? 2000 + v : v;
        else p[k] = v;
      });
      const d = new Date(p.y, p.M - 1, p.d, p.H, p.m, p.s);
      return d.getMonth() === p.M - 1 ? d : null;
    },
    format(date, format, locale) {
      const loc = this.normalizeLocale(locale);
      if (format === 'relative') return this.relative(date, loc);
      const f = (o) => new Intl.DateTimeFormat(loc, o).format(date);
      const pad = (n) => String(n).padStart(2, '0');
      return format.replace(/'([^']*)'|PPPP|PPP|PP|P|yyyy|yy|MMMM|MMM|MM|M|dd|d|EEEE|E|HH|H|mm|m|ss|s/g, (t, lit) => {
        if (lit !== undefined) return lit;
        switch (t) {
          case 'PPPP': return f({ dateStyle: 'full' });
          case 'PPP': return f({ dateStyle: 'long' });
          case 'PP': return f({ dateStyle: 'medium' });
          case 'P': return f({ dateStyle: 'short' });
          case 'yyyy': return String(date.getFullYear());
          case 'yy': return String(date.getFullYear()).slice(-2);
          case 'MMMM': return f({ month: 'long' });
          case 'MMM': return f({ month: 'short' });
          case 'MM': return pad(date.getMonth() + 1);
          case 'M': return String(date.getMonth() + 1);
          case 'dd': return pad(date.getDate());
          case 'd': return String(date.getDate());
          case 'EEEE': return f({ weekday: 'long' });
          case 'E': return f({ weekday: 'short' });
          case 'HH': return pad(date.getHours());
          case 'H': return String(date.getHours());
          case 'mm': return pad(date.getMinutes());
          case 'm': return String(date.getMinutes());
          case 'ss': return pad(date.getSeconds());
          case 's': return String(date.getSeconds());
          default: return t;
        }
      });
    },
    relative(date, locale) {
      const rtf = new Intl.RelativeTimeFormat(locale, { numeric: 'auto' });
      const diff = (date.getTime() - Date.now()) / 1000;
      const units = [['year', 31536000], ['month', 2592000], ['week', 604800], ['day', 86400], ['hour', 3600], ['minute', 60]];
      for (const [unit, s] of units) if (Math.abs(diff) >= s) return rtf.format(Math.round(diff / s), unit);
      return rtf.format(Math.round(diff), 'second');
    },
    toISODate(d) {
      const pad = (n) => String(n).padStart(2, '0');
      return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`;
    },
    addDays(d, n) { const r = new Date(d); r.setDate(r.getDate() + n); return r; },
    addMonths(d, n) { const r = new Date(d); r.setMonth(r.getMonth() + n); return r; },
    addYears(d, n) { const r = new Date(d); r.setFullYear(r.getFullYear() + n); return r; },
  };

  const DATE_CSS = `
:host { display: inline; }
slot { display: none; }
:host(:state(invalid)) { color: var(--ds-date-color-invalid); }`;

  /**
   * Date formatée (attribut `date`, contenu texte ou propriété `date`).
   * `format` : P, PP, PPP, PPPP, yyyy, MM, dd, EEEE, HH, mm… ou `relative`.
   */
  class RotomecaDate extends BaseElement {
    static styles = DATE_CSS;
    static template = `<time id="text" part="date-text"></time><slot></slot>`;
    static upgradeProperties = ['date'];
    #source = null;
    #date = null;
    #timer = 0;

    get date() { return this.#date; }
    set date(v) { this.setDate(v); }
    getDate() { return this.#date; }
    setDate(input) { this.#apply(input); }
    addDays(n) { if (this.#date) this.setDate(DateUtils.addDays(this.#date, n)); }
    addMonths(n) { if (this.#date) this.setDate(DateUtils.addMonths(this.#date, n)); }
    addYears(n) { if (this.#date) this.setDate(DateUtils.addYears(this.#date, n)); }

    update(changed) {
      if (changed.has('date') && this.hasAttribute('date')) this.#apply(this.getAttribute('date'), false);
      else if (changed.has('*') && this.#source === null) this.#apply(this.getAttribute('date') ?? this.textContent.trim() ?? null, false);
      else if (changed.has('start-format') && typeof this.#source === 'string') this.#apply(this.#source, false);
      this.#render();
    }

    slotChanged() {
      if (this.hasAttribute('date')) return;
      const text = this.textContent.trim();
      if (text && text !== this.#source) this.#apply(text);
    }

    onDisconnect() {
      clearInterval(this.#timer);
      this.#timer = 0;
    }

    #apply(input, notify = true) {
      this.#source = input;
      let next = null;
      if (input instanceof Date) next = input;
      else if (typeof input === 'string' && input) {
        next = this.startFormat && input.trim() !== 'now'
          ? DateUtils.parse(input, this.startFormat)
          : DateUtils.parseAuto(input);
      }
      if (!DateUtils.isValid(next)) next = null;
      const previous = this.#date;
      if (previous?.getTime() === next?.getTime()) return;
      this.#date = next;
      if (notify) this.requestUpdate('value');
      this.emit('rds-date:change', { newValue: next, oldValue: previous });
    }

    #render() {
      const out = this.$('#text');
      this.setState('invalid', !this.#date);
      if (!this.#date) {
        out.textContent = '';
        out.removeAttribute('datetime');
        return;
      }
      out.dateTime = DateUtils.toISODate(this.#date);
      try {
        out.textContent = DateUtils.format(this.#date, this.format, this.locale);
      } catch (error) {
        console.error('[rds-date] Erreur de formatage', error);
        out.textContent = 'Date invalide';
        this.setState('invalid', true);
      }
      // Une date relative se rafraîchit chaque minute.
      if (this.format === 'relative' && !this.#timer) this.#timer = setInterval(() => this.requestUpdate('tick'), 60000);
      else if (this.format !== 'relative' && this.#timer) { clearInterval(this.#timer); this.#timer = 0; }
    }

    static Create(dateInput, options = {}) {
      const el = document.createElement('rds-date');
      if (options.format) el.format = options.format;
      if (options.locale) el.locale = options.locale;
      if (options.startFormat) el.startFormat = options.startFormat;
      if (typeof dateInput === 'string') el.append(dateInput);
      else if (dateInput) el.date = dateInput;
      return el;
    }
  }
  defineAttrs(RotomecaDate, {
    format: ['format', 'string', DateUtils.DEFAULT_FORMAT],
    locale: ['locale', 'string', DateUtils.DEFAULT_LOCALE],
    startFormat: ['start-format', 'string', ''],
  });
  RotomecaDate.observedAttributes = [...RotomecaDate.observedAttributes, 'date'];
  // L'attribut `date` est lu par update ; la propriété `date` (getter/setter) reste celle de la classe.

  // ════════════════════════════════════════════════════════════════════════════
  //  Fragment & Flexbox (light DOM)
  // ════════════════════════════════════════════════════════════════════════════

  /** Regroupe des éléments sans boîte de rendu (`display: contents`). */
  class RotomecaFragment extends BaseElement {
    static light = true;
    onConnect() {
      if (this.style.display !== 'contents') this.style.display = 'contents';
    }
  }

  const SPACE_STEPS = ['1', '1-5', '2', '3', '4', '6', '8', '12'];

  /** Conteneur flex déclaratif. */
  class RotomecaFlexBox extends BaseElement {
    static light = true;
    onConnect() {
      adoptGlobal('flexbox', `
rds-fragment { display: contents; }
rds-flexbox { display: flex; flex-direction: row; align-items: var(--_align, normal); justify-content: var(--_justify, normal); gap: var(--_gap, 0); flex-wrap: var(--_wrap, nowrap); }
rds-flexbox[mode='column'] { flex-direction: column; }
rds-flexbox:state(inverted-row) { flex-direction: row-reverse; }
rds-flexbox:state(inverted-column) { flex-direction: column-reverse; }`);
    }
    update() {
      this.setState('inverted-row', this.inverted && this.mode !== 'column');
      this.setState('inverted-column', this.inverted && this.mode === 'column');
      this.style.setProperty('--_align', this.align);
      this.style.setProperty('--_justify', this.justify);
      const gap = this.gap;
      if (!gap) this.style.removeProperty('--_gap');
      else this.style.setProperty('--_gap', SPACE_STEPS.includes(gap) ? `var(--ds-space-${gap})` : gap);
      this.style.setProperty('--_wrap', this.wrap ? 'wrap' : 'nowrap');
    }
  }
  defineAttrs(RotomecaFlexBox, {
    mode: ['mode', 'string', 'row'],
    inverted: ['inverted', 'boolean'],
    align: ['align', 'string', 'normal'],
    justify: ['justify', 'string', 'normal'],
    gap: ['gap', 'string', ''],
    wrap: ['wrap', 'boolean'],
  });

  // ════════════════════════════════════════════════════════════════════════════
  //  Champ (brique commune input / select) : anneau animé, libellé flottant, messages
  // ════════════════════════════════════════════════════════════════════════════

  try {
    CSS.registerProperty({ name: '--rds-input-angle', syntax: '<angle>', inherits: false, initialValue: '0deg' });
  } catch {
    /* déjà enregistrée ou non supportée : anneau statique */
  }

  const FIELD_CSS = `
:host {
  --_line: var(--ds-input-border);
  --_radius: var(--ds-input-radius, 0.625rem);
  display: block;
  color: var(--ds-input-text);
}
.addons { display: flex; align-items: stretch; gap: var(--ds-space-2, 0.5rem); }
.addon__inner { position: relative; display: flex; flex: 1; min-width: 0; border-radius: var(--_radius); }
.addon__inner::before {
  content: ''; position: absolute; inset: 0; z-index: 2;
  padding: 2px; border-radius: inherit; pointer-events: none;
  opacity: 0; transition: opacity var(--_d-long) var(--_ease);
  background: conic-gradient(from var(--rds-input-angle, 0deg),
    var(--ds-input-ring-1), var(--ds-input-ring-2), var(--ds-input-ring-3), var(--ds-input-ring-4), var(--ds-input-ring-1));
  -webkit-mask: linear-gradient(#000 0 0) content-box, linear-gradient(#000 0 0);
  -webkit-mask-composite: xor;
  mask: linear-gradient(#000 0 0) content-box exclude, linear-gradient(#000 0 0);
}
.addon__inner:focus-within::before { opacity: 1; animation: rds-input-spin 2.4s linear infinite; }
.addon__inner { transition: box-shadow var(--_d-medium) var(--_ease); }
.addon__inner:focus-within { box-shadow: 0 0 calc(var(--_fx-glow) * 22px) color-mix(in srgb, var(--ds-input-ring-1) calc(var(--_fx-glow) * 35%), transparent); }
@keyframes rds-input-spin { to { --rds-input-angle: 360deg; } }

.input-like {
  box-sizing: border-box; flex: 1; min-width: 0; min-height: 3rem;
  padding: var(--ds-space-3, 0.75rem) var(--ds-space-4, 1rem);
  font: inherit; font-size: 1rem; line-height: 1.5rem;
  color: var(--ds-input-text);
  background-color: var(--ds-input-background);
  border: none; border-radius: var(--_radius);
  box-shadow: inset 0 0 0 1px var(--_line);
  caret-color: var(--ds-input-ring-1);
  transition: background-color var(--_d-medium) var(--_ease), box-shadow var(--_d-medium) var(--_ease);
}
.input-like:hover:not(:disabled) { box-shadow: inset 0 0 0 1px var(--_line), inset 0 0 0 100vmax color-mix(in srgb, var(--ds-control-state-layer) 4%, transparent); }
.input-like:focus, .input-like:focus-visible { outline: none; }
.input-like:disabled { cursor: not-allowed; opacity: var(--ds-opacity-disabled, 0.55); }
.input-like::placeholder { color: var(--ds-input-hint); opacity: 0.85; transition: opacity var(--_d-medium) var(--_ease); }

.floating-label {
  display: none; position: absolute; z-index: 1;
  left: var(--ds-space-4, 1rem); right: var(--ds-space-4, 1rem); top: 0.875rem;
  overflow: hidden; white-space: nowrap; text-overflow: ellipsis;
  font-size: 1rem; line-height: 1.5rem;
  color: var(--ds-input-hint); pointer-events: none;
  transform-origin: left top;
  transition: transform var(--_d-medium) var(--_ease), color var(--_d-medium) var(--_ease);
}
:host(:state(has-label)) .floating-label { display: block; }
:host(:state(has-label)) .input-like { min-height: 3.5rem; padding-top: 1.5rem; padding-bottom: 0.375rem; }
:host(:state(has-label)) .input-like::placeholder { opacity: 0; }
:host(:state(has-label)) .addon__inner:focus-within .input-like::placeholder { opacity: 0.85; }
/* Libellé monté : transform seul (taille 0.75 → 12px), pas d'animation de top/font-size. */
:host(:state(has-label):state(value)) .floating-label,
:host(:state(has-label):state(always-float)) .floating-label,
:host(:state(has-label)) .addon__inner:focus-within .floating-label {
  transform: translateY(-0.5rem) scale(0.75);
  font-weight: 600;
  right: calc(var(--ds-space-4, 1rem) - 33%);
}
:host(:state(has-label)) .addon__inner:focus-within .floating-label { color: var(--ds-input-ring-1); }

.trailing-icon {
  display: none; position: absolute; top: 50%; right: var(--ds-space-4, 1rem);
  transform: translateY(-50%); pointer-events: none; color: var(--ds-input-hint);
  --ds-icon-size: 1.25rem;
}
:host(:state(have-icon)) .trailing-icon { display: block; }
:host(:state(have-icon)) .input-like { padding-right: 3rem; }
:host(:state(have-icon)) .floating-label { right: 3rem; }

.messages { display: grid; gap: var(--ds-space-1, 0.25rem); margin-top: var(--ds-space-1-5, 0.375rem); padding-inline: var(--ds-space-1, 0.25rem); }
.messages:not(:has(rds-message:not([hidden]))) { display: none; }

:host(:state(success)) { --_line: var(--ds-input-border-success); }
:host(:state(error)) { --_line: var(--ds-input-border-error); }
:host(:state(success)) .addon__inner::before { background: var(--ds-input-border-success); opacity: 1; animation: none; }
:host(:state(error)) .addon__inner::before { background: var(--ds-input-border-error); opacity: 1; animation: none; }
:host(:state(error)) .floating-label, :host(:state(error)) .addon__inner:focus-within .floating-label { color: var(--ds-text-danger); }
:host(:state(disabled)) { cursor: not-allowed; }
:host(:state(disabled)) .addon__inner::before { display: none; }

@media (prefers-reduced-motion: reduce) { .addon__inner:focus-within::before { animation: none; } }
@media (forced-colors: active) {
  .input-like { border: 1px solid FieldText; }
  .addon__inner::before { display: none; }
  .addon__inner:focus-within .input-like { outline: 3px solid Highlight; }
}`;

  const FIELD_MESSAGES = `
<div class="messages">
  <rds-message id="hint" hidden><slot name="hint" id="hint-slot"></slot></rds-message>
  <rds-message id="state-msg" hidden>
    <span id="success-text" hidden><slot name="success"><span id="success-fallback">Le champ est valide.</span></slot></span>
    <span id="error-text" hidden><slot name="error" id="error-slot"><span id="error-fallback">Le champ est invalide.</span></slot></span>
  </rds-message>
</div>`;

  /** Logique partagée des champs : états de validation, messages, libellé. */
  class FieldElement extends BaseFormElement {
    static shadowOptions = { mode: 'open', delegatesFocus: true };
    touched = false;

    /** Contrôle natif interne (input ou select). */
    get control() { return null; }

    syncStates() {
      const control = this.control;
      const forced = this.getAttribute('state');
      const nativeError = this.touched && !control.validity.valid && !control.disabled;
      const state = forced === 'success' || forced === 'error' ? forced : nativeError ? 'error' : '';
      this.setState('success', state === 'success');
      this.setState('error', state === 'error');
      const msg = this.$('#state-msg');
      msg.hidden = !state;
      msg.setAttribute('state', state);
      this.$('#success-text').hidden = state !== 'success';
      this.$('#error-text').hidden = state !== 'error';
      // Message natif quand aucun message d'erreur n'est fourni.
      this.$('#error-fallback').textContent = (!forced && control.validationMessage) || 'Ce champ contient une erreur.';
      control.setAttribute('aria-invalid', String(state === 'error'));
      this.internals.setValidity(
        control.validity.valid ? {} : this.#flags(control.validity),
        control.validationMessage,
        control,
      );
    }

    #flags(v) {
      const out = {};
      for (const k of ['valueMissing', 'typeMismatch', 'patternMismatch', 'tooLong', 'tooShort', 'rangeUnderflow', 'rangeOverflow', 'stepMismatch', 'badInput', 'customError'])
        if (v[k]) out[k] = true;
      return out;
    }

    syncLabelStates() {
      this.setState('has-label', hasContent(this.$('#label-slot')));
      this.$('#hint').hidden = !hasContent(this.$('#hint-slot'));
      // Description accessible : indice + message d'état.
      const ids = [];
      if (!this.$('#hint').hidden) ids.push('hint');
      if (!this.$('#state-msg').hidden) ids.push('state-msg');
      if (ids.length) this.control.setAttribute('aria-describedby', ids.join(' '));
      else this.control.removeAttribute('aria-describedby');
    }

    beforeValidate() {
      this.touched = true;
      this.syncStates();
    }

    onConnect() {
      this.listen(this, 'invalid', () => {
        this.touched = true;
        this.syncStates();
        this.syncLabelStates();
      });
    }

    setSuccessState(message) { return this.#force('success', message); }
    setErrorState(message) { return this.#force('error', message); }
    clearState() {
      this.removeAttribute('state');
      this.#setSlotText('success', null);
      this.#setSlotText('error', null);
      return this;
    }
    setHint(text) { return this.#setSlotText('hint', text); }
    removeHint() { return this.#setSlotText('hint', null); }
    #force(state, message) {
      this.setAttribute('state', state);
      if (message) this.#setSlotText(state, message);
      return this;
    }
    #setSlotText(name, text) {
      for (const c of [...this.children]) if (c.getAttribute('slot') === name) c.remove();
      if (text) {
        const span = document.createElement('span');
        span.slot = name;
        span.textContent = text;
        this.append(span);
      }
      return this;
    }
  }

  // ════════════════════════════════════════════════════════════════════════════
  //  Input
  // ════════════════════════════════════════════════════════════════════════════

  const SYNCED_ATTRIBUTES = ['pattern', 'minlength', 'maxlength', 'autocomplete', 'inputmode', 'spellcheck', 'min', 'max', 'step', 'list'];
  const ALWAYS_FLOAT_TYPES = ['date', 'time', 'datetime-local', 'month', 'week', 'color', 'range', 'file'];

  const INPUT_CSS = FIELD_CSS + `
output {
  display: none; position: absolute; right: var(--ds-space-4, 1rem); bottom: 0.375rem;
  font-variant-numeric: tabular-nums; font-weight: 600; font-size: 0.875rem;
}
:host(:state(has-output)) output { display: block; }
:host(:state(has-output)) .floating-label { transform: translateY(-0.5rem) scale(0.75); font-weight: 600; }
.input-like[type='color'] { padding: 0.25rem; cursor: pointer; min-height: 3rem; }
:host(:state(has-label)) .input-like[type='color'] { padding: 1.5rem 0.75rem 0.375rem; }
.input-like[type='range'] { -webkit-appearance: none; appearance: none; padding-right: 4rem; cursor: pointer; --_pct: 50%; }
.input-like[type='range']::-webkit-slider-runnable-track { height: 0.375rem; border-radius: 999px; background: linear-gradient(to right, var(--ds-control-checked) var(--_pct), var(--ds-background-surface-strong) var(--_pct)); }
.input-like[type='range']::-moz-range-track { height: 0.375rem; border-radius: 999px; background: var(--ds-background-surface-strong); }
.input-like[type='range']::-moz-range-progress { height: 0.375rem; border-radius: 999px; background: var(--ds-control-checked); }
.input-like[type='range']::-webkit-slider-thumb { -webkit-appearance: none; width: 1.25rem; height: 1.25rem; margin-top: -0.4375rem; border: 0; border-radius: 50%; background: var(--ds-control-checked); box-shadow: 0 0 0 0 transparent; transition: transform var(--_d-short) var(--_ease), box-shadow var(--_d-short) var(--_ease); }
.input-like[type='range']::-moz-range-thumb { width: 1.25rem; height: 1.25rem; border: 0; border-radius: 50%; background: var(--ds-control-checked); }
.input-like[type='range']:hover::-webkit-slider-thumb { box-shadow: 0 0 0 0.5rem color-mix(in srgb, var(--ds-control-state-layer) 12%, transparent); }
.input-like[type='range']:active::-webkit-slider-thumb { transform: scale(1.15); }
.input-like::-webkit-calendar-picker-indicator { cursor: pointer; opacity: 0.7; }
.input-like[type='search']::-webkit-search-cancel-button { display: none; }
#input__button { display: none; align-self: stretch; --ds-button-radius: var(--_radius); }
:host(:state(have-button)) #input__button { display: inline-flex; }
:host(:state(button-flat)) #input__button::part(button) { background-color: var(--ds-input-background); box-shadow: inset 0 0 0 1px var(--_line); border: 0; }
:host(:state(button-flat)) #input__button::part(button):hover { background-color: var(--ds-background-action-tertiary-active); }
/* Bouton « en ligne » (variantes) : posé dans le champ, rond, sans bordure. */
:host(:state(button-inline)) .addons { position: relative; }
:host(:state(button-inline)) #input__button { position: absolute; right: 0.375rem; top: 50%; transform: translateY(-50%); z-index: 3; }
:host(:state(button-inline)) .input-like { padding-right: 3.25rem; }
:host(:state(button-inline):state(have-icon)) .trailing-icon { right: 3.5rem; }
:host(:state(button-inline):state(have-icon)) .input-like { padding-right: 6rem; }`;

  /**
   * Champ de saisie : vrai `<input>` natif, associé aux formulaires, libellé flottant,
   * anneau de focus animé, icône, bouton interne, indice et messages de validation.
   */
  class RotomecaInput extends FieldElement {
    static styles = INPUT_CSS;
    static inputType = null;
    static defaultIcon = '';
    static upgradeProperties = ['value'];
    static template = `
<div class="container">
  <div class="addons">
    <div class="addon__inner">
      <input id="input" class="input-like" type="text" part="input" />
      <label id="label" for="input" class="floating-label"><slot id="label-slot"></slot></label>
      <rds-icon id="input__icon" class="trailing-icon"></rds-icon>
      <output id="output" for="input"></output>
    </div>
    <rds-button id="input__button" variant="primary"><slot id="button-slot" name="button"></slot></rds-button>
  </div>
  ${FIELD_MESSAGES}
</div>`;

    #initial = '';
    #dirty = false;

    get control() { return this.$('#input'); }
    get inputElement() { return this.control; }

    get value() { return this.control.value; }
    set value(v) {
      this.control.value = v === null || v === undefined ? '' : String(v);
      this.#dirty = true;
      this.afterValueChange();
    }
    get valueAsNumber() { return this.control.valueAsNumber; }
    set valueAsNumber(v) { this.control.valueAsNumber = v; this.#dirty = true; this.afterValueChange(); }
    get valueAsDate() { return this.control.valueAsDate; }
    set valueAsDate(v) { this.control.valueAsDate = v; this.#dirty = true; this.afterValueChange(); }
    get type() { return this.resolveType(); }
    set type(v) { this.setAttribute('type', v); }
    select() { this.control.select(); }

    // Points d'extension des variantes
    resolveType() { return this.constructor.inputType ?? (this.getAttribute('type') || 'text'); }
    resolveIcon() { return this.constructor.defaultIcon; }
    resolveButton() { return null; }
    resolveOutput() { return null; }
    configureInput() {}
    onButtonClick() {}
    refreshInput() { this.afterValueChange(); }

    build() {
      this.#initial = this.getAttribute('value') ?? '';
      this.control.value = this.#initial;
      this.setFormValue(this.control.value);
    }

    onConnect() {
      super.onConnect();
      const input = this.control;
      this.listen(input, 'input', () => { this.#dirty = true; this.afterValueChange(); });
      this.listen(input, 'change', () => {
        this.touched = true;
        this.afterValueChange();
        this.dispatchEvent(new Event('change', { bubbles: true }));
      });
      this.listen(input, 'blur', () => { this.touched = true; this.afterValueChange(); });
      this.listen(this.$('#input__button'), 'click', (event) => {
        this.emit('rds-input:button-click', { innerEvent: event });
        this.onButtonClick(event);
      });
    }

    update(changed) {
      const input = this.control;
      if (changed.has('value') && !this.#dirty) {
        this.#initial = this.getAttribute('value') ?? '';
        input.value = this.#initial;
      }
      input.type = this.resolveType();
      this.setState('always-float', ALWAYS_FLOAT_TYPES.includes(input.type));
      input.placeholder = this.getAttribute('placeholder') || '';
      input.disabled = this.effectivelyDisabled;
      input.readOnly = this.hasAttribute('readonly');
      input.required = this.required;
      for (const name of SYNCED_ATTRIBUTES) {
        const v = this.getAttribute(name);
        if (v === null) input.removeAttribute(name);
        else input.setAttribute(name, v);
      }
      const aria = this.getAttribute('aria-label');
      if (aria) input.setAttribute('aria-label', aria);
      else input.removeAttribute('aria-label');
      this.configureInput(input);
      this.setState('disabled', input.disabled);
      const icon = this.getAttribute('icon') ?? this.resolveIcon();
      this.setState('have-icon', !!icon);
      if (icon) this.$('#input__icon').setAttribute('name', icon);
      this.afterValueChange(false);
    }

    afterValueChange(full = true) {
      const input = this.control;
      this.setFormValue(input.value);
      this.setState('value', input.value !== '');
      this.#syncOutput();
      this.#syncButton();
      this.syncStates();
      this.syncLabelStates();
      if (full) this.emit('rds-input:value', { value: input.value });
    }

    slotChanged() {
      this.syncLabelStates();
      this.#syncButton();
    }

    #syncOutput() {
      const text = this.resolveOutput();
      this.setState('has-output', text !== null);
      this.$('#output').textContent = text ?? '';
    }

    #syncButton() {
      const button = this.$('#input__button');
      const attr = this.getAttribute('button');
      let config = null;
      let inline = false;
      if (attr !== null || this.hasAttribute('button-icon')) {
        config = {
          variant: BUTTON_VARIANTS.includes(attr) ? attr : 'primary',
          icon: this.getAttribute('button-icon') || '',
          label: this.getAttribute('button-label') || '',
        };
      } else {
        config = this.resolveButton();
        inline = !!config;
      }
      this.setState('have-button', !!config);
      this.setState('button-inline', inline);
      if (!config) return;
      const hasText = hasContent(this.$('#button-slot'));
      button.setAttribute('variant', config.variant || 'primary');
      if (config.icon) button.setAttribute('icon-before', config.icon);
      else button.removeAttribute('icon-before');
      if (config.label) button.setAttribute('label', config.label);
      else button.removeAttribute('label');
      button.toggleAttribute('rounded', inline);
      button.setAttribute('size', inline ? 'sm' : 'md');
      button.toggleAttribute('disabled', this.effectivelyDisabled);
      this.setState('button-flat', !inline && config.variant === 'tertiary');
      this.setState('obi', !hasText && !!config.icon);
    }

    onFormReset() {
      this.control.value = this.#initial;
      this.#dirty = false;
      this.touched = false;
      this.afterValueChange(false);
    }
    onFormRestore(state) {
      this.control.value = typeof state === 'string' ? state : '';
      this.#dirty = true;
      this.afterValueChange(false);
    }

    enableButton({ text, icon, label, variation = 'primary' } = {}) {
      this.setAttribute('button', variation);
      if (icon !== undefined) this.setAttribute('button-icon', icon);
      if (label !== undefined) this.setAttribute('button-label', label);
      if (text !== undefined) {
        for (const c of [...this.children]) if (c.getAttribute('slot') === 'button') c.remove();
        const s = document.createElement('span');
        s.slot = 'button';
        s.textContent = text;
        this.append(s);
      }
      return this;
    }
    hideButton() {
      for (const n of ['button', 'button-icon', 'button-label']) this.removeAttribute(n);
      for (const c of [...this.children]) if (c.getAttribute('slot') === 'button') c.remove();
      return this;
    }
    setIcon(icon) { this.setAttribute('icon', icon); return this; }
    removeIcon() { this.removeAttribute('icon'); return this; }
  }
  RotomecaInput.observedAttributes = [
    ...BaseFormElement.observedAttributes,
    'type', 'placeholder', 'value', 'readonly', 'state', 'icon', 'button', 'button-icon', 'button-label', 'aria-label',
    ...SYNCED_ATTRIBUTES,
  ];

  function defaultAttribute(host, input, name, value) {
    if (!host.hasAttribute(name) && input.getAttribute(name) !== value) input.setAttribute(name, value);
  }

  class RotomecaInputText extends RotomecaInput { static inputType = 'text'; }
  class RotomecaInputNumber extends RotomecaInput {
    static inputType = 'number';
    configureInput(input) { defaultAttribute(this, input, 'inputmode', 'decimal'); }
    stepUp(n = 1) { this.control.stepUp(n); this.refreshInput(); }
    stepDown(n = 1) { this.control.stepDown(n); this.refreshInput(); }
  }
  class RotomecaInputDate extends RotomecaInput { static inputType = 'date'; }
  class RotomecaInputTime extends RotomecaInput { static inputType = 'time'; }
  class RotomecaInputDateTime extends RotomecaInput { static inputType = 'datetime-local'; }
  class RotomecaInputPassword extends RotomecaInput {
    static inputType = 'password';
    #visible = false;
    get visible() { return this.#visible; }
    set visible(v) { this.#visible = !!v; this.requestUpdate('visible'); }
    resolveType() { return this.#visible ? 'text' : 'password'; }
    configureInput(input) { defaultAttribute(this, input, 'autocomplete', 'current-password'); }
    resolveButton() {
      return this.#visible
        ? { icon: 'eye-off', label: 'Masquer le mot de passe', variant: 'tertiary' }
        : { icon: 'eye', label: 'Afficher le mot de passe', variant: 'tertiary' };
    }
    onButtonClick() {
      this.visible = !this.#visible;
      this.emit('rds-input-password:toggle', { visible: this.#visible });
    }
  }
  class RotomecaInputSearch extends RotomecaInput {
    static inputType = 'search';
    static defaultIcon = 'search';
    onConnect() {
      super.onConnect();
      this.listen(this.control, 'keydown', (e) => {
        if (e.key === 'Enter') this.emit('rds-input-search:submit', { value: this.value });
        if (e.key === 'Escape' && this.value) { this.value = ''; this.emit('rds-input-search:clear'); }
      });
    }
    resolveButton() { return this.control.value ? { icon: 'x', label: 'Effacer la recherche', variant: 'tertiary' } : null; }
    onButtonClick() {
      this.value = '';
      this.control.focus();
      this.emit('rds-input-search:clear');
    }
  }
  class RotomecaInputEmail extends RotomecaInput {
    static inputType = 'email';
    static defaultIcon = 'mail';
    configureInput(i) { defaultAttribute(this, i, 'autocomplete', 'email'); defaultAttribute(this, i, 'inputmode', 'email'); }
  }
  class RotomecaInputTel extends RotomecaInput {
    static inputType = 'tel';
    static defaultIcon = 'phone';
    configureInput(i) { defaultAttribute(this, i, 'autocomplete', 'tel'); defaultAttribute(this, i, 'inputmode', 'tel'); }
  }
  class RotomecaInputUrl extends RotomecaInput {
    static inputType = 'url';
    static defaultIcon = 'link';
    configureInput(i) { defaultAttribute(this, i, 'autocomplete', 'url'); defaultAttribute(this, i, 'inputmode', 'url'); }
  }
  class RotomecaInputColor extends RotomecaInput { static inputType = 'color'; }
  class RotomecaInputRange extends RotomecaInput {
    static inputType = 'range';
    resolveOutput() {
      const i = this.control;
      const min = Number(i.min || 0);
      const max = Number(i.max || 100);
      i.style.setProperty('--_pct', `${((Number(i.value) - min) / (max - min || 1)) * 100}%`);
      return i.value;
    }
  }

  // ════════════════════════════════════════════════════════════════════════════
  //  Select
  // ════════════════════════════════════════════════════════════════════════════

  const SELECT_CSS = FIELD_CSS + `
select.input-like {
  appearance: none; -webkit-appearance: none;
  padding-right: 3rem; cursor: pointer; text-overflow: ellipsis;
}
.chevron {
  position: absolute; top: 50%; right: var(--ds-space-4, 1rem); z-index: 1;
  translate: 0 -50%; pointer-events: none; color: var(--ds-input-hint);
  --ds-icon-size: 1.25rem;
  transition: rotate var(--_d-medium) var(--_ease), color var(--_d-medium) var(--_ease);
}
.addon__inner:focus-within .chevron { color: var(--ds-input-ring-1); }
:host(:state(open)) .chevron { rotate: 180deg; }
/* Libellé monté dès qu'une option est choisie, ou qu'un placeholder est affiché. */
:host(:state(has-label):state(placeholder)) .floating-label { transform: translateY(-0.5rem) scale(0.75); font-weight: 600; }
:host(:state(empty-choice)) select.input-like { color: var(--ds-input-hint); }

/* Select personnalisable (navigateurs récents) : liste stylée et animée. */
@supports (appearance: base-select) {
  select.input-like, select.input-like::picker(select) { appearance: base-select; }
  select.input-like::picker-icon { display: none; }
  select.input-like { display: flex; align-items: center; }
  :host(:state(has-label)) select.input-like { align-items: flex-end; }
  select.input-like::picker(select) {
    margin-block: 0.375rem;
    padding: 0.375rem;
    border: 1px solid var(--ds-border-subtle);
    border-radius: var(--ds-radius-lg, 1rem);
    background: var(--ds-background-overlay);
    color: var(--ds-text-default);
    box-shadow: var(--ds-shadow-3);
    opacity: 0; transform: translateY(-6px) scale(0.98); transform-origin: top center;
    transition: opacity var(--_d-medium) var(--_ease-in), transform var(--_d-long) var(--_ease-in), overlay var(--_d-medium) allow-discrete, display var(--_d-medium) allow-discrete;
  }
  select.input-like:open::picker(select) { opacity: 1; transform: none; }
  @starting-style { select.input-like:open::picker(select) { opacity: 0; transform: translateY(-6px) scale(0.98); } }
  option {
    display: flex; align-items: center; gap: 0.5rem;
    min-height: 2.5rem; padding: 0.5rem 0.75rem;
    border-radius: var(--ds-radius-xs, 0.25rem);
    transition: background-color var(--_d-instant) var(--_ease);
  }
  option:hover, option:focus-visible { background: var(--ds-background-option-hover); outline: none; }
  option:checked { background: var(--ds-background-option-selected); font-weight: 600; }
  option::checkmark { order: 1; margin-left: auto; color: var(--ds-control-checked); }
  option:disabled { opacity: var(--ds-opacity-disabled, 0.55); }
  optgroup { font-weight: 600; }
  optgroup legend { padding: 0.5rem 0.75rem 0.25rem; font-size: 0.75rem; color: var(--ds-text-muted); }
  select.input-like:open { --_line: var(--ds-input-ring-1); }
  :host(:state(open)) .chevron { rotate: none; }
  select.input-like:open ~ .chevron { rotate: 180deg; }
}`;

  /**
   * Liste déroulante : `<select>` natif (accessible, mobile), options en light DOM recopiées,
   * libellé flottant, anneau de focus du champ, liste stylée là où `appearance: base-select` existe.
   */
  class RotomecaSelect extends FieldElement {
    static styles = SELECT_CSS;
    static template = `
<div class="container">
  <div class="addon__inner">
    <select id="select" class="input-like" part="select"></select>
    <label for="select" class="floating-label"><slot name="label" id="label-slot"></slot><span id="label-attr"></span></label>
    <rds-icon class="chevron" name="chevron-down"></rds-icon>
  </div>
  <slot id="options" hidden></slot>
  ${FIELD_MESSAGES}
</div>`;
    #observer = null;
    #initial = null;

    get control() { return this.$('#select'); }
    get value() { return this.control.value; }
    set value(v) { this.control.value = v; this.#afterChange(false); }
    get selectedIndex() { return this.control.selectedIndex; }
    get options() { return this.control.options; }

    onConnect() {
      super.onConnect();
      const select = this.control;
      this.#observer = new MutationObserver(() => this.#syncOptions());
      this.#observer.observe(this, { childList: true, subtree: true, characterData: true, attributeFilter: ['value', 'selected', 'disabled', 'label'] });
      this.#syncOptions();
      this.listen(select, 'change', () => {
        this.touched = true;
        this.#afterChange(true);
        this.dispatchEvent(new Event('change', { bubbles: true }));
      });
      this.listen(select, 'input', () => this.#afterChange(false));
      this.listen(select, 'blur', () => { this.touched = true; this.setState('open', false); this.#afterChange(false); });
      // Rotation du chevron : `:open` si supporté, sinon approximation clavier/souris.
      this.listen(select, 'pointerdown', () => this.setState('open', !this.hasState('open')));
      this.listen(select, 'keydown', (e) => {
        if ([' ', 'Enter', 'ArrowDown', 'ArrowUp'].includes(e.key) && (e.altKey || e.key === ' ' || e.key === 'Enter')) this.setState('open', true);
        if (e.key === 'Escape' || e.key === 'Tab') this.setState('open', false);
      });
      this.listen(select, 'change', () => this.setState('open', false));
    }

    onDisconnect() {
      this.#observer?.disconnect();
      this.#observer = null;
    }

    update() {
      const select = this.control;
      select.disabled = this.effectivelyDisabled;
      select.required = this.required;
      this.setState('disabled', select.disabled);
      this.$('#label-attr').textContent = hasContent(this.$('#label-slot')) ? '' : this.getAttribute('label') || '';
      this.#syncOptions();
    }

    syncLabelStates() {
      super.syncLabelStates();
      if (this.getAttribute('label')) this.setState('has-label', true);
    }

    #syncOptions() {
      const select = this.control;
      if (!select) return;
      const previous = select.value;
      const frag = document.createDocumentFragment();
      const placeholder = this.getAttribute('placeholder');
      if (placeholder !== null) {
        const o = document.createElement('option');
        o.value = '';
        o.textContent = placeholder;
        o.disabled = this.required;
        frag.append(o);
      }
      for (const child of this.children) {
        if (child.localName === 'option' || child.localName === 'optgroup' || child.localName === 'hr') frag.append(child.cloneNode(true));
      }
      select.replaceChildren(frag);
      const selected = [...this.querySelectorAll('option')].find((o) => o.hasAttribute('selected'));
      if (this.#initial === null) this.#initial = selected ? selected.value : placeholder !== null ? '' : select.value;
      if (previous && [...select.options].some((o) => o.value === previous)) select.value = previous;
      else if (selected) select.value = selected.value;
      else if (placeholder !== null) select.value = '';
      this.#afterChange(false);
    }

    #afterChange(notify) {
      const select = this.control;
      this.setFormValue(select.value);
      this.setState('value', true);
      this.setState('placeholder', true);
      this.setState('empty-choice', select.value === '' && this.hasAttribute('placeholder'));
      this.syncStates();
      this.syncLabelStates();
      if (notify) this.emit('rds-select:change', { value: select.value });
    }

    slotChanged() {
      this.syncLabelStates();
    }

    onFormReset() {
      this.control.value = this.#initial ?? '';
      this.touched = false;
      this.#afterChange(false);
    }
    onFormRestore(state) {
      if (typeof state === 'string') this.control.value = state;
      this.#afterChange(false);
    }
  }
  RotomecaSelect.observedAttributes = [...BaseFormElement.observedAttributes, 'label', 'placeholder', 'state'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Radio
  // ════════════════════════════════════════════════════════════════════════════

  const RADIO_CSS = `
:host { display: inline-flex; vertical-align: middle; cursor: pointer; outline: none; -webkit-tap-highlight-color: transparent; }
:host(:state(disabled)) { cursor: not-allowed; opacity: var(--ds-opacity-disabled, 0.55); }
.root { display: inline-flex; align-items: center; gap: var(--ds-space-2, 0.5rem); min-height: 2.5rem; }
.control { position: relative; flex: none; width: 2.5rem; height: 2.5rem; display: grid; place-items: center; margin-inline: -0.625rem -0.375rem; }
.halo {
  position: absolute; inset: 0; border-radius: 50%;
  background: var(--ds-control-state-layer);
  opacity: 0; transform: scale(0.6);
  transition: opacity var(--_d-short) var(--_ease), transform var(--_d-medium) var(--_ease);
}
:host(:hover:not(:state(disabled))) .halo { opacity: var(--ds-opacity-state-hover, 0.08); transform: scale(1); }
:host(:active:not(:state(disabled))) .halo { opacity: var(--ds-opacity-state-pressed, 0.12); transform: scale(0.9); }
.ring {
  position: relative; width: 1.25rem; height: 1.25rem; border-radius: 50%;
  border: 2px solid var(--ds-control-border);
  display: grid; place-items: center;
  transition: border-color var(--_d-medium) var(--_ease);
}
.dot {
  width: 0.625rem; height: 0.625rem; border-radius: 50%;
  background: var(--ds-control-checked);
  transform: scale(0); opacity: 0;
  transition: transform var(--_d-medium) var(--_ease-pop), opacity var(--_d-short) var(--_ease);
}
:host(:state(checked)) .ring { border-color: var(--ds-control-checked); box-shadow: 0 0 calc(var(--_fx-glow) * 12px) color-mix(in srgb, var(--ds-control-checked) calc(var(--_fx-glow) * 45%), transparent); }
.ring { transition: border-color var(--_d-medium) var(--_ease), box-shadow var(--_d-medium) var(--_ease); }
:host(:state(checked)) .dot { transform: scale(1); opacity: 1; }
:host(:state(checked):hover) .ring { border-color: var(--ds-control-checked-hover); }
:host(:focus-visible) .ring { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 3px; }
:host(:state(error)) .ring { border-color: var(--ds-input-border-error); }
.label { font: inherit; line-height: 1.5rem; color: var(--ds-text-default); }
.label:empty { display: none; }
@media (forced-colors: active) { .ring { border-color: CanvasText; } .dot { background: CanvasText; } }`;

  /**
   * Bouton radio associé aux formulaires. Les radios de même `name` (même formulaire / racine)
   * forment un groupe : un seul coché, flèches pour se déplacer, tabulation itinérante.
   */
  class RotomecaRadio extends BaseFormElement {
    static styles = RADIO_CSS;
    static template = `<span class="root"><span class="control" part="control"><span class="halo"></span><span class="ring"><span class="dot"></span></span></span><span class="label" part="label"><slot></slot></span></span>`;
    #checked = false;
    #initial = false;

    get checked() { return this.#checked; }
    set checked(v) { this.#setChecked(!!v, false); }
    get value() { return this.getAttribute('value') ?? 'on'; }
    set value(v) { this.setAttribute('value', v); }

    build() {
      this.internals.role = 'radio';
      this.#initial = this.hasAttribute('checked');
      this.#checked = this.#initial;
    }

    onConnect() {
      this.listen(this, 'click', () => this.#select());
      this.listen(this, 'keydown', (e) => this.#onKey(e));
      queueMicrotask(() => this.#syncGroup());
    }

    attributeChanged(name, _o, v) {
      if (name === 'checked') { this.#initial = v !== null; this.#setChecked(v !== null, false); }
    }

    update() {
      const disabled = this.effectivelyDisabled;
      this.setState('disabled', disabled);
      this.setState('checked', this.#checked);
      this.internals.ariaChecked = String(this.#checked);
      this.internals.ariaDisabled = String(disabled);
      this.internals.ariaRequired = String(this.required);
      this.setFormValue(this.#checked ? this.value : null);
      this.#syncValidity();
      this.#syncTabIndex();
    }

    group() {
      const root = this.getRootNode();
      const name = this.name;
      if (!name) return [this];
      return [...root.querySelectorAll('rds-radio')].filter((r) => r.name === name && r.internals.form === this.internals.form);
    }

    #setChecked(on, notify) {
      if (on === this.#checked) return;
      this.#checked = on;
      if (on) for (const r of this.group()) if (r !== this && r.checked) r.#setChecked(false, false);
      this.#syncGroup();
      if (notify) {
        this.dispatchEvent(new Event('input', { bubbles: true, composed: true }));
        this.dispatchEvent(new Event('change', { bubbles: true }));
      }
    }

    #syncGroup() {
      for (const r of this.group()) r.requestUpdate('group');
    }

    #select() {
      if (this.effectivelyDisabled || this.#checked) return;
      this.#setChecked(true, true);
    }

    #onKey(e) {
      if (e.key === ' ') { e.preventDefault(); this.#select(); return; }
      const dir = { ArrowDown: 1, ArrowRight: 1, ArrowUp: -1, ArrowLeft: -1 }[e.key];
      if (!dir) return;
      e.preventDefault();
      const enabled = this.group().filter((r) => !r.effectivelyDisabled);
      const i = enabled.indexOf(this);
      const next = enabled[(i + dir + enabled.length) % enabled.length];
      if (next && next !== this) {
        next.focus();
        next.#setChecked(true, true);
      }
    }

    #syncTabIndex() {
      const group = this.group().filter((r) => !r.effectivelyDisabled);
      const focusable = group.find((r) => r.checked) || group[0];
      this.tabIndex = this.effectivelyDisabled ? -1 : focusable === this ? 0 : -1;
    }

    #syncValidity() {
      const missing = this.required && !this.group().some((r) => r.checked);
      if (missing) this.internals.setValidity({ valueMissing: true }, 'Veuillez sélectionner une option.');
      else this.internals.setValidity({});
      this.setState('error', missing && this.hasState('touched'));
    }

    beforeValidate() { this.setState('touched', true); this.#syncGroup(); }
    onFormReset() { this.#checked = this.#initial; this.setState('touched', false); this.#syncGroup(); }
    onFormRestore(state) { this.#checked = state === this.value; this.#syncGroup(); }
  }
  RotomecaRadio.observedAttributes = [...BaseFormElement.observedAttributes, 'checked', 'value'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Switch
  // ════════════════════════════════════════════════════════════════════════════

  const SWITCH_CSS = `
:host { display: inline-flex; vertical-align: middle; cursor: pointer; outline: none; -webkit-tap-highlight-color: transparent; }
:host(:state(disabled)) { cursor: not-allowed; opacity: var(--ds-opacity-disabled, 0.55); }
.root { display: inline-flex; align-items: center; gap: var(--ds-space-3, 0.75rem); min-height: 2.5rem; }
:host([label-position='start']) .root { flex-direction: row-reverse; }
.track {
  position: relative; flex: none;
  width: 3.25rem; height: 2rem; border-radius: var(--ds-radius-full, 999px);
  background: var(--ds-switch-track);
  box-shadow: inset 0 0 0 2px var(--ds-control-border);
  transition: background-color var(--_d-medium) var(--_ease), box-shadow var(--_d-medium) var(--_ease);
}
.thumb {
  position: absolute; top: 0.25rem; left: 0.25rem;
  width: 1.5rem; height: 1.5rem; border-radius: 50%;
  display: grid; place-items: center;
  background: var(--ds-switch-thumb);
  transform: scale(0.667);
  transition: transform var(--_d-long) var(--_ease-pop), background-color var(--_d-medium) var(--_ease), box-shadow var(--_d-medium) var(--_ease);
}
.thumb::before {
  content: ''; position: absolute; inset: -0.5rem; border-radius: 50%;
  background: var(--ds-control-state-layer); opacity: 0;
  transition: opacity var(--_d-short) var(--_ease);
}
:host(:hover:not(:state(disabled))) .thumb::before { opacity: var(--ds-opacity-state-hover, 0.08); }
:host(:active:not(:state(disabled))) .thumb { transform: translateX(var(--_x, 0)) scale(1.15); }
:host(:active:not(:state(disabled))) .thumb::before { opacity: var(--ds-opacity-state-pressed, 0.12); }
.thumb rds-icon { --ds-icon-size: 1rem; opacity: 0; transform: scale(0.4) rotate(-45deg); transition: opacity var(--_d-short) var(--_ease), transform var(--_d-medium) var(--_ease-in); }
#icon-off { position: absolute; color: var(--ds-switch-track); }
:host(:state(checked)) .track { background: var(--ds-control-checked); box-shadow: inset 0 0 0 2px var(--ds-control-checked), 0 0 calc(var(--_fx-glow) * 16px) color-mix(in srgb, var(--ds-control-checked) calc(var(--_fx-glow) * 45%), transparent); }
:host(:state(checked):hover:not(:state(disabled))) .track { background: var(--ds-control-checked-hover); box-shadow: inset 0 0 0 2px var(--ds-control-checked-hover); }
:host(:state(checked)) .thumb { --_x: 1.25rem; transform: translateX(1.25rem) scale(1); background: var(--ds-switch-thumb-checked); box-shadow: var(--ds-shadow-1); }
:host(:state(checked)) #icon-on { color: var(--ds-switch-icon-checked); opacity: 1; transform: none; }
:host([icons]:not(:state(checked))) .thumb { transform: scale(1); }
:host([icons]:not(:state(checked))) #icon-off { opacity: 1; transform: none; }
:host(:focus-visible) .track { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 2px; }
.label { font: inherit; line-height: 1.5rem; color: var(--ds-text-default); }
.label:empty { display: none; }
@media (forced-colors: active) { .track { border: 2px solid CanvasText; } .thumb { background: CanvasText; } }`;

  /** Interrupteur on/off (rôle `switch`), associé aux formulaires. Effet immédiat, sans validation. */
  class RotomecaSwitch extends BaseFormElement {
    static styles = SWITCH_CSS;
    static template = `<span class="root"><span class="track" part="track"><span class="thumb" part="thumb"><rds-icon id="icon-on" name="check"></rds-icon><rds-icon id="icon-off" name="x"></rds-icon></span></span><span class="label" part="label"><slot></slot></span></span>`;
    #checked = false;
    #initial = false;

    get checked() { return this.#checked; }
    set checked(v) { this.#set(!!v, false); }
    get value() { return this.getAttribute('value') ?? 'on'; }
    set value(v) { this.setAttribute('value', v); }
    toggle(force) { this.#set(force === undefined ? !this.#checked : !!force, false); }

    build() {
      this.internals.role = 'switch';
      this.#initial = this.hasAttribute('checked');
      this.#checked = this.#initial;
    }

    onConnect() {
      this.listen(this, 'click', () => { if (!this.effectivelyDisabled) this.#set(!this.#checked, true); });
      this.listen(this, 'keydown', (e) => {
        if (e.key === ' ' || e.key === 'Enter') {
          e.preventDefault();
          if (!this.effectivelyDisabled) this.#set(!this.#checked, true);
        }
      });
    }

    attributeChanged(name, _o, v) {
      if (name === 'checked') { this.#initial = v !== null; this.#set(v !== null, false); }
    }

    update() {
      const disabled = this.effectivelyDisabled;
      this.setState('disabled', disabled);
      this.setState('checked', this.#checked);
      this.internals.ariaChecked = String(this.#checked);
      this.internals.ariaDisabled = String(disabled);
      this.tabIndex = disabled ? -1 : 0;
      this.setFormValue(this.#checked ? this.value : null);
      if (this.required && !this.#checked) this.internals.setValidity({ valueMissing: true }, 'Veuillez activer cette option.');
      else this.internals.setValidity({});
    }

    #set(on, notify) {
      if (on === this.#checked) return;
      this.#checked = on;
      this.requestUpdate('checked-state');
      if (notify) {
        this.dispatchEvent(new Event('input', { bubbles: true, composed: true }));
        this.dispatchEvent(new Event('change', { bubbles: true }));
        this.emit('rds-switch:change', { checked: on });
      }
    }

    onFormReset() { this.#checked = this.#initial; this.requestUpdate('reset'); }
    onFormRestore(state) { this.#checked = state === this.value; this.requestUpdate('restore'); }
  }
  RotomecaSwitch.observedAttributes = [...BaseFormElement.observedAttributes, 'checked', 'value', 'icons'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Superpositions : positionnement et infobulle (briques partagées)
  // ════════════════════════════════════════════════════════════════════════════

  const OPPOSITE = { top: 'bottom', bottom: 'top', left: 'right', right: 'left' };

  /** Place un élément flottant (`position: fixed`) autour d'une ancre, avec retournement et maintien dans la fenêtre. */
  function placeFloating(el, anchor, placement = 'bottom-start', gap = 8) {
    const a = anchor.getBoundingClientRect();
    const f = el.getBoundingClientRect();
    const vw = document.documentElement.clientWidth;
    const vh = window.innerHeight;
    let [side, align = 'center'] = placement.split('-');
    const room = { top: a.top, bottom: vh - a.bottom, left: a.left, right: vw - a.right };
    const need = side === 'top' || side === 'bottom' ? f.height + gap : f.width + gap;
    if (room[side] < need && room[OPPOSITE[side]] > room[side]) side = OPPOSITE[side];
    let x;
    let y;
    if (side === 'top' || side === 'bottom') {
      y = side === 'top' ? a.top - gap - f.height : a.bottom + gap;
      x = align === 'start' ? a.left : align === 'end' ? a.right - f.width : a.left + (a.width - f.width) / 2;
    } else {
      x = side === 'left' ? a.left - gap - f.width : a.right + gap;
      y = align === 'start' ? a.top : align === 'end' ? a.bottom - f.height : a.top + (a.height - f.height) / 2;
    }
    el.style.left = `${Math.round(Math.max(8, Math.min(x, vw - f.width - 8)))}px`;
    el.style.top = `${Math.round(Math.max(8, Math.min(y, vh - f.height - 8)))}px`;
    el.dataset.side = side;
  }

  const supportsPopover = typeof HTMLElement.prototype.showPopover === 'function';
  function showLayer(el) {
    if (supportsPopover) { if (!el.matches(':popover-open')) el.showPopover(); }
    else el.setAttribute('data-open', '');
  }
  function hideLayer(el) {
    if (supportsPopover) { if (el.matches(':popover-open')) el.hidePopover(); }
    else el.removeAttribute('data-open');
  }
  function isLayerOpen(el) {
    return supportsPopover ? el.matches(':popover-open') : el.hasAttribute('data-open');
  }

  const TIP_CSS = `
.tip {
  position: fixed; inset: auto; margin: 0; border: 0;
  max-width: min(20rem, calc(100vw - 16px));
  padding: 0.375rem 0.625rem;
  font: inherit; font-size: 0.8125rem; line-height: 1.125rem; font-weight: 500;
  color: var(--ds-text-inverse); background: var(--ds-background-inverse);
  border-radius: var(--ds-radius-xs, 0.25rem);
  box-shadow: var(--ds-shadow-2);
  pointer-events: none; overflow: visible;
  opacity: 0; transform: scale(0.94);
  transition: opacity var(--_d-short) var(--_ease), transform var(--_d-short) var(--_ease), overlay var(--_d-short) allow-discrete, display var(--_d-short) allow-discrete;
}
.tip[data-side='top'] { transform-origin: bottom center; }
.tip[data-side='bottom'] { transform-origin: top center; }
.tip:popover-open, .tip[data-open] { opacity: 1; transform: none; }
@starting-style { .tip:popover-open { opacity: 0; transform: scale(0.94); } }
.tip:not([popover]) { display: none; }
.tip:not([popover])[data-open] { display: block; z-index: var(--ds-z-toast, 1100); }`;

  /** Contrôleur d'infobulle : survol / focus (délai), Échap, clic pour les écrans tactiles. */
  class TipController {
    #show = 0;
    #hide = 0;
    constructor(host, tip, getAnchor, getPlacement) {
      this.host = host;
      this.tip = tip;
      this.getAnchor = getAnchor;
      this.getPlacement = getPlacement;
      if (supportsPopover) tip.setAttribute('popover', 'manual');
    }
    connect() {
      const h = this.host;
      h.listen(h, 'pointerenter', (e) => { if (e.pointerType !== 'touch') this.open(400); });
      h.listen(h, 'pointerleave', () => this.close(100));
      h.listen(h, 'focusin', () => this.open(0));
      h.listen(h, 'focusout', () => this.close(0));
      h.listen(h, 'keydown', (e) => { if (e.key === 'Escape' && isLayerOpen(this.tip)) { e.stopPropagation(); this.close(0); } });
      h.listen(window, 'scroll', () => this.close(0), { passive: true, capture: true });
    }
    open(delay) {
      clearTimeout(this.#hide);
      clearTimeout(this.#show);
      this.#show = setTimeout(() => {
        if (!this.tip.textContent.trim() && !this.tip.querySelector('slot')?.assignedNodes().length) return;
        showLayer(this.tip);
        placeFloating(this.tip, this.getAnchor(), this.getPlacement(), 8);
      }, delay);
    }
    close(delay) {
      clearTimeout(this.#show);
      clearTimeout(this.#hide);
      this.#hide = setTimeout(() => hideLayer(this.tip), delay);
    }
    toggle() {
      if (isLayerOpen(this.tip)) this.close(0);
      else this.open(0);
    }
  }

  // ════════════════════════════════════════════════════════════════════════════
  //  Tooltip
  // ════════════════════════════════════════════════════════════════════════════

  /** Infobulle autour d'un déclencheur (texte court, non interactif). */
  class RotomecaTooltip extends BaseElement {
    static styles = `:host { display: inline-flex; vertical-align: middle; position: relative; }` + TIP_CSS;
    static template = `<slot id="trigger"></slot><div class="tip" id="tip" role="tooltip" part="tooltip"><span id="text"></span><slot name="content"></slot></div>`;
    #ctl = null;

    build() {
      this.#ctl = new TipController(this, this.$('#tip'), () => this.#trigger() || this, () => this.placement);
    }
    onConnect() { this.#ctl.connect(); }
    #trigger() {
      return this.$('#trigger').assignedElements()[0] || null;
    }
    update() {
      this.$('#text').textContent = this.text;
      const trigger = this.#trigger();
      // Le déclencheur est en light DOM : la description passe par aria-description.
      if (trigger && this.text) trigger.setAttribute('aria-description', this.text);
    }
    slotChanged() { this.requestUpdate('slot'); }
    show() { this.#ctl.open(0); }
    hide() { this.#ctl.close(0); }
  }
  defineAttrs(RotomecaTooltip, {
    text: ['text', 'string', ''],
    placement: ['placement', 'string', 'top'],
  });

  // ════════════════════════════════════════════════════════════════════════════
  //  Helper : icône « ? » avec infobulle
  // ════════════════════════════════════════════════════════════════════════════

  const HELPER_CSS = `
:host { display: inline-flex; vertical-align: middle; }
button {
  position: relative; display: inline-grid; place-items: center;
  width: 1.5rem; height: 1.5rem; padding: 0; margin: -0.125rem;
  border: 0; border-radius: 50%; background: transparent;
  color: var(--ds-text-muted); cursor: help;
  transition: color var(--_d-instant) var(--_ease), background-color var(--_d-instant) var(--_ease), transform var(--_d-short) var(--_ease);
  outline: 3px solid transparent; outline-offset: 0;
}
button::before {
  content: ''; position: absolute; inset: -0.5rem; border-radius: 50%;
}
button:hover, :host(:state(open)) button { color: var(--ds-text-action-tertiary); background: var(--ds-background-action-tertiary-hover); }
button:active { transform: scale(0.92); }
button:focus-visible { outline-color: var(--ds-focus-ring-color); outline-offset: 2px; }
rds-icon { --ds-icon-size: 1.125rem; }
:host([size='sm']) button { width: 1.25rem; height: 1.25rem; }
:host([size='sm']) rds-icon { --ds-icon-size: 1rem; }
:host([size='lg']) button { width: 2rem; height: 2rem; }
:host([size='lg']) rds-icon { --ds-icon-size: 1.375rem; }` + TIP_CSS;

  /**
   * Aide contextuelle : un bouton « ? » qui affiche une infobulle (attribut `title` ou `text`,
   * ou contenu riche dans le slot par défaut). Survol, focus clavier, ou toucher pour les mobiles.
   */
  class RotomecaHelper extends BaseElement {
    static styles = HELPER_CSS;
    static template = `<button type="button" id="btn" part="button" aria-describedby="tip"><rds-icon name="circle-help"></rds-icon></button><div class="tip" id="tip" role="tooltip" part="tooltip"><span id="text"></span><slot></slot></div>`;
    static shadowOptions = { mode: 'open', delegatesFocus: true };
    #ctl = null;
    #text = '';

    build() {
      const tip = this.$('#tip');
      this.#ctl = new TipController(this, tip, () => this.$('#btn'), () => this.placement);
      new MutationObserver(() => this.setState('open', isLayerOpen(tip))).observe(tip, { attributes: true });
    }
    onConnect() {
      this.#ctl.connect();
      this.listen(this.$('#btn'), 'click', () => this.#ctl.toggle());
      this.listen(this.$('#tip'), 'toggle', (e) => this.setState('open', e.newState === 'open'));
    }
    attributeChanged(name, _o, v) {
      // `title` natif afficherait une seconde bulle : il est repris puis retiré.
      if (name === 'title' && v !== null) {
        this.#text = v;
        this.removeAttribute('title');
      }
    }
    update() {
      const text = this.text || this.#text;
      this.$('#text').textContent = text;
      this.$('#btn').setAttribute('aria-label', this.label || 'Aide');
    }
    get title() { return this.text || this.#text; }
    set title(v) { this.text = v; }
    show() { this.#ctl.open(0); }
    hide() { this.#ctl.close(0); }
  }
  defineAttrs(RotomecaHelper, {
    text: ['text', 'string', ''],
    label: ['label', 'string', ''],
    placement: ['placement', 'string', 'top'],
    size: ['size', 'string', 'md'],
  });
  RotomecaHelper.observedAttributes = [...RotomecaHelper.observedAttributes, 'title'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Checkbox
  // ════════════════════════════════════════════════════════════════════════════

  const CHECKBOX_CSS = `
:host { display: inline-flex; vertical-align: middle; cursor: pointer; outline: none; -webkit-tap-highlight-color: transparent; }
:host(:state(disabled)) { cursor: not-allowed; opacity: var(--ds-opacity-disabled, 0.55); }
.root { display: inline-flex; align-items: flex-start; gap: var(--ds-space-2, 0.5rem); min-height: 2.5rem; padding-block: 0.5rem; }
.control { position: relative; flex: none; width: 2.5rem; height: 2.5rem; display: grid; place-items: center; margin: -0.5rem -0.375rem -0.5rem -0.625rem; }
.halo { position: absolute; inset: 0; border-radius: 50%; background: var(--ds-control-state-layer); opacity: 0; transform: scale(0.6); transition: opacity var(--_d-short) var(--_ease), transform var(--_d-medium) var(--_ease); }
:host(:hover:not(:state(disabled))) .halo { opacity: var(--ds-opacity-state-hover, 0.08); transform: scale(1); }
:host(:active:not(:state(disabled))) .halo { opacity: var(--ds-opacity-state-pressed, 0.12); transform: scale(0.9); }
.box {
  position: relative; width: 1.25rem; height: 1.25rem; border-radius: var(--ds-radius-xs, 0.25rem);
  border: 2px solid var(--ds-control-border); background: transparent;
  display: grid; place-items: center; color: var(--ds-text-action-primary);
  transition: background-color var(--_d-medium) var(--_ease), border-color var(--_d-medium) var(--_ease);
}
svg { width: 0.875rem; height: 0.875rem; overflow: visible; }
path { fill: none; stroke: currentColor; stroke-width: 3; stroke-linecap: round; stroke-linejoin: round; }
#check { stroke-dasharray: 20; stroke-dashoffset: 20; transition: stroke-dashoffset var(--_d-medium) var(--_ease-in); }
#dash { stroke-dasharray: 12; stroke-dashoffset: 12; transition: stroke-dashoffset var(--_d-short) var(--_ease); }
:host(:state(checked)) .box, :host(:state(mixed)) .box { background: var(--ds-control-checked); border-color: var(--ds-control-checked); box-shadow: 0 0 calc(var(--_fx-glow) * 12px) color-mix(in srgb, var(--ds-control-checked) calc(var(--_fx-glow) * 45%), transparent); animation: rds-box-pop calc(var(--_fx-glow) * 320ms) var(--_ease-pop); }
@keyframes rds-box-pop { 0% { transform: scale(0.8); } 60% { transform: scale(1.12); } 100% { transform: scale(1); } }
:host(:state(checked):hover) .box, :host(:state(mixed):hover) .box { background: var(--ds-control-checked-hover); border-color: var(--ds-control-checked-hover); }
:host(:state(checked)) #check { stroke-dashoffset: 0; }
:host(:state(mixed)) #dash { stroke-dashoffset: 0; }
:host(:focus-visible) .box { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 3px; }
:host(:state(error)) .box { border-color: var(--ds-input-border-error); }
.text { display: grid; gap: 0.125rem; }
.label { line-height: 1.5rem; margin-top: -0.125rem; color: var(--ds-text-default); }
.hint { font-size: 0.875rem; line-height: 1.25rem; color: var(--ds-text-muted); }
.hint:not(:has(slot)) , .hint:empty { display: none; }
:host(:not(:state(has-hint))) .hint { display: none; }
@media (forced-colors: active) { .box { border-color: CanvasText; } :host(:state(checked)) .box { background: Highlight; } }`;

  /** Case à cocher associée aux formulaires, avec état indéterminé et coche dessinée. */
  class RotomecaCheckbox extends BaseFormElement {
    static styles = CHECKBOX_CSS;
    static template = `<span class="root"><span class="control" part="control"><span class="halo"></span><span class="box"><svg viewBox="0 0 14 14" aria-hidden="true"><path id="check" d="M2 7.5 5.5 11 12 3.5"/><path id="dash" d="M2.5 7h9"/></svg></span></span><span class="text"><span class="label" part="label"><slot></slot></span><span class="hint"><slot name="hint" id="hint"></slot></span></span></span>`;
    #checked = false;
    #initial = false;
    #indeterminate = false;

    get checked() { return this.#checked; }
    set checked(v) { this.#set(!!v, false); }
    get indeterminate() { return this.#indeterminate; }
    set indeterminate(v) { this.#indeterminate = !!v; this.requestUpdate('indeterminate'); }
    get value() { return this.getAttribute('value') ?? 'on'; }
    set value(v) { this.setAttribute('value', v); }

    build() {
      this.internals.role = 'checkbox';
      this.#initial = this.hasAttribute('checked');
      this.#checked = this.#initial;
      this.#indeterminate = this.hasAttribute('indeterminate');
    }
    onConnect() {
      this.listen(this, 'click', (e) => { if (e.target.closest?.('a')) return; this.#toggle(); });
      this.listen(this, 'keydown', (e) => { if (e.key === ' ') { e.preventDefault(); this.#toggle(); } });
    }
    attributeChanged(name, _o, v) {
      if (name === 'checked') { this.#initial = v !== null; this.#set(v !== null, false); }
      if (name === 'indeterminate') this.#indeterminate = v !== null;
    }
    slotChanged() { this.setState('has-hint', hasContent(this.$('#hint'))); }
    update() {
      const disabled = this.effectivelyDisabled;
      this.setState('disabled', disabled);
      this.setState('checked', this.#checked && !this.#indeterminate);
      this.setState('mixed', this.#indeterminate);
      this.setState('has-hint', hasContent(this.$('#hint')));
      this.internals.ariaChecked = this.#indeterminate ? 'mixed' : String(this.#checked);
      this.internals.ariaDisabled = String(disabled);
      this.internals.ariaRequired = String(this.required);
      this.tabIndex = disabled ? -1 : 0;
      this.setFormValue(this.#checked ? this.value : null);
      const missing = this.required && !this.#checked;
      if (missing) this.internals.setValidity({ valueMissing: true }, 'Veuillez cocher cette case.');
      else this.internals.setValidity({});
      this.setState('error', this.getAttribute('state') === 'error' || (missing && this.hasState('touched')));
    }
    #toggle() {
      if (this.effectivelyDisabled) return;
      this.#indeterminate = false;
      this.#set(!this.#checked, true);
    }
    #set(on, notify) {
      if (on === this.#checked && !notify) return;
      this.#checked = on;
      this.requestUpdate('checked-state');
      if (notify) {
        this.setState('touched', true);
        this.dispatchEvent(new Event('input', { bubbles: true, composed: true }));
        this.dispatchEvent(new Event('change', { bubbles: true }));
      }
    }
    beforeValidate() { this.setState('touched', true); this.requestUpdate('validate'); }
    onFormReset() { this.#checked = this.#initial; this.setState('touched', false); this.requestUpdate('reset'); }
    onFormRestore(state) { this.#checked = state === this.value; this.requestUpdate('restore'); }
  }
  RotomecaCheckbox.observedAttributes = [...BaseFormElement.observedAttributes, 'checked', 'indeterminate', 'value', 'state'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Textarea
  // ════════════════════════════════════════════════════════════════════════════

  const TEXTAREA_CSS = FIELD_CSS + `
textarea.input-like {
  resize: vertical; min-height: calc(var(--_rows, 3) * 1.5rem + 1.5rem);
  field-sizing: content; max-height: var(--_max, 20rem);
}
:host([resize='none']) textarea.input-like { resize: none; }
:host(:state(has-label)) textarea.input-like { min-height: calc(var(--_rows, 3) * 1.5rem + 2.25rem); padding-top: 1.625rem; }
.counter {
  position: absolute; right: var(--ds-space-4, 1rem); bottom: -1.5rem;
  font-size: 0.75rem; line-height: 1rem; font-variant-numeric: tabular-nums; color: var(--ds-text-muted);
}
.counter:empty { display: none; }
:host(:state(over)) .counter { color: var(--ds-text-danger); font-weight: 600; }
:host(:state(has-counter)) .messages { padding-right: 4.5rem; }
:host(:state(has-counter)) .container { padding-bottom: 0.25rem; }
:host(:state(has-counter):not(:has(.messages rds-message:not([hidden])))) .container { padding-bottom: 1.25rem; }`;

  /** Zone de texte multiligne : libellé flottant, hauteur auto, compteur de caractères. */
  class RotomecaTextarea extends FieldElement {
    static styles = TEXTAREA_CSS;
    static upgradeProperties = ['value'];
    static template = `
<div class="container">
  <div class="addon__inner">
    <textarea id="input" class="input-like" part="textarea"></textarea>
    <label for="input" class="floating-label"><slot id="label-slot"></slot></label>
    <span class="counter" id="counter" aria-live="polite"></span>
  </div>
  ${FIELD_MESSAGES}
</div>`;
    #initial = '';
    #dirty = false;

    get control() { return this.$('#input'); }
    get value() { return this.control.value; }
    set value(v) { this.control.value = v ?? ''; this.#dirty = true; this.#after(); }

    build() {
      this.#initial = this.getAttribute('value') ?? this.textContentValue();
      this.control.value = this.#initial;
    }
    /** Contenu initial via l'attribut `value` uniquement (le slot sert au libellé). */
    textContentValue() { return ''; }
    onConnect() {
      super.onConnect();
      const t = this.control;
      this.listen(t, 'input', () => { this.#dirty = true; this.#after(true); });
      this.listen(t, 'change', () => { this.touched = true; this.#after(); this.dispatchEvent(new Event('change', { bubbles: true })); });
      this.listen(t, 'blur', () => { this.touched = true; this.#after(); });
    }
    update(changed) {
      const t = this.control;
      if (changed.has('value') && !this.#dirty) { this.#initial = this.getAttribute('value') ?? ''; t.value = this.#initial; }
      t.placeholder = this.getAttribute('placeholder') || '';
      t.disabled = this.effectivelyDisabled;
      t.readOnly = this.hasAttribute('readonly');
      t.required = this.required;
      for (const n of ['minlength', 'maxlength', 'spellcheck', 'autocomplete']) {
        const v = this.getAttribute(n);
        if (v === null) t.removeAttribute(n); else t.setAttribute(n, v);
      }
      this.style.setProperty('--_rows', String(Number(this.getAttribute('rows')) || 3));
      const max = this.getAttribute('max-rows');
      if (max) this.style.setProperty('--_max', `calc(${Number(max)} * 1.5rem + 2.25rem)`);
      this.setState('disabled', t.disabled);
      this.#after();
    }
    #after(notify = false) {
      const t = this.control;
      this.setFormValue(t.value);
      this.setState('value', t.value !== '');
      const max = Number(this.getAttribute('maxlength')) || 0;
      this.setState('has-counter', !!max);
      this.setState('over', !!max && t.value.length >= max);
      this.$('#counter').textContent = max ? `${t.value.length} / ${max}` : '';
      this.syncStates();
      this.syncLabelStates();
      if (notify) this.emit('rds-textarea:value', { value: t.value });
    }
    slotChanged() { this.syncLabelStates(); }
    onFormReset() { this.control.value = this.#initial; this.#dirty = false; this.touched = false; this.#after(); }
    onFormRestore(state) { this.control.value = typeof state === 'string' ? state : ''; this.#after(); }
  }
  RotomecaTextarea.observedAttributes = [...BaseFormElement.observedAttributes, 'value', 'placeholder', 'readonly', 'state', 'rows', 'max-rows', 'minlength', 'maxlength', 'spellcheck', 'autocomplete'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Input file (ajout de fichiers)
  // ════════════════════════════════════════════════════════════════════════════

  const formatSize = (bytes) => {
    const units = ['o', 'Ko', 'Mo', 'Go'];
    let i = 0;
    let n = bytes;
    while (n >= 1024 && i < units.length - 1) { n /= 1024; i++; }
    return `${n.toLocaleString('fr', { maximumFractionDigits: i ? 1 : 0 })} ${units[i]}`;
  };

  const INPUT_FILE_CSS = `
:host { display: block; color: var(--ds-text-default); }
.label { display: block; margin-bottom: var(--ds-space-2, 0.5rem); font-weight: 600; line-height: 1.5rem; }
.label:not(:has(*)) { display: none; }
:host(:not(:state(has-label))) .label { display: none; }
input { position: absolute; width: 1px; height: 1px; opacity: 0; pointer-events: none; }
.zone {
  position: relative; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: var(--ds-space-2, 0.5rem);
  min-height: 8rem; padding: var(--ds-space-6, 1.5rem) var(--ds-space-4, 1rem);
  text-align: center; cursor: pointer;
  background: var(--ds-input-background);
  border: 2px dashed var(--ds-input-border); border-radius: var(--ds-radius-lg, 1rem);
  transition: background-color var(--_d-medium) var(--_ease), border-color var(--_d-medium) var(--_ease), transform var(--_d-medium) var(--_ease);
}
.zone:hover { border-color: var(--ds-control-checked); }
:host(:state(dragging)) .zone { border-style: solid; border-color: var(--ds-control-checked); background: var(--ds-background-surface-strong); transform: scale(1.01); box-shadow: 0 0 calc(var(--_fx-glow) * 24px) color-mix(in srgb, var(--ds-control-checked) calc(var(--_fx-glow) * 35%), transparent); }
:host(:focus-within) .zone { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 2px; }
:host(:state(error)) .zone { border-color: var(--ds-input-border-error); }
:host(:state(disabled)) .zone { cursor: not-allowed; opacity: var(--ds-opacity-disabled, 0.55); }
.zone rds-icon { --ds-icon-size: 2rem; color: var(--ds-text-action-tertiary); transition: transform var(--_d-long) var(--_ease-in); }
:host(:state(dragging)) .zone rds-icon { transform: translateY(-4px) scale(1.1); }
.cta { font-weight: 600; color: var(--ds-text-action-tertiary); text-decoration: underline; text-underline-offset: 3px; }
.small { font-size: 0.875rem; line-height: 1.25rem; color: var(--ds-text-muted); }
ul { list-style: none; margin: var(--ds-space-2, 0.5rem) 0 0; padding: 0; display: grid; gap: var(--ds-space-1, 0.25rem); }
li {
  display: flex; align-items: center; gap: var(--ds-space-2, 0.5rem);
  padding: 0.375rem 0.375rem 0.375rem 0.75rem; border-radius: var(--ds-input-radius, 0.625rem);
  background: var(--ds-background-surface-variant);
  animation: rds-file-in var(--_d-long) var(--_ease-in);
}
li rds-icon { --ds-icon-size: 1.125rem; color: var(--ds-text-muted); }
.name { flex: 1; min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.size { font-size: 0.75rem; color: var(--ds-text-muted); font-variant-numeric: tabular-nums; }
.messages { display: grid; gap: var(--ds-space-1, 0.25rem); margin-top: var(--ds-space-1-5, 0.375rem); }
@keyframes rds-file-in { from { opacity: 0; transform: translateY(-4px); } }`;

  /** Ajout de fichiers : zone de dépôt (glisser-déposer) + parcourir, liste des fichiers, validation. */
  class RotomecaInputFile extends BaseFormElement {
    static styles = INPUT_FILE_CSS;
    static template = `
<span class="label" part="label"><slot id="label-slot"></slot></span>
<label class="zone" part="zone">
  <input id="input" type="file" />
  <rds-icon name="cloud-upload"></rds-icon>
  <span><span class="cta" id="cta"></span> <span class="small" id="drop"></span></span>
  <span class="small" id="constraints"><slot name="hint" id="hint-slot"></slot></span>
</label>
<ul id="list" part="list"></ul>
<div class="messages"><rds-message id="error" state="error" hidden></rds-message></div>`;
    #files = [];
    #touched = false;

    get files() { return [...this.#files]; }
    get control() { return this.$('#input'); }

    onConnect() {
      const input = this.control;
      const zone = this.$('.zone');
      this.listen(input, 'change', () => { this.#add([...input.files]); input.value = ''; });
      this.listen(zone, 'dragover', (e) => { e.preventDefault(); if (!this.effectivelyDisabled) this.setState('dragging', true); });
      this.listen(zone, 'dragleave', () => this.setState('dragging', false));
      this.listen(zone, 'drop', (e) => {
        e.preventDefault();
        this.setState('dragging', false);
        if (!this.effectivelyDisabled) this.#add([...e.dataTransfer.files]);
      });
      this.listen(this.$('#list'), 'click', (e) => {
        const btn = e.target.closest('rds-icon-button');
        if (btn) this.remove(Number(btn.dataset.index));
      });
    }
    update() {
      const input = this.control;
      input.disabled = this.effectivelyDisabled;
      input.multiple = this.hasAttribute('multiple');
      input.accept = this.getAttribute('accept') || '';
      this.setState('disabled', input.disabled);
      this.setState('has-label', hasContent(this.$('#label-slot')));
      this.$('#cta').textContent = this.getAttribute('button-text') || (input.multiple ? 'Parcourir les fichiers' : 'Parcourir');
      this.$('#drop').textContent = this.getAttribute('drop-text') ?? 'ou glissez-déposez ici';
      this.#sync();
    }
    slotChanged() { this.setState('has-label', hasContent(this.$('#label-slot'))); }
    remove(index) {
      this.#files.splice(index, 1);
      this.#touched = true;
      this.#sync();
      this.dispatchEvent(new Event('change', { bubbles: true }));
    }
    clear() { this.#files = []; this.#sync(); }
    #add(list) {
      this.#touched = true;
      const multiple = this.hasAttribute('multiple');
      this.#files = multiple ? [...this.#files, ...list] : list.slice(0, 1);
      this.#sync();
      this.dispatchEvent(new Event('change', { bubbles: true }));
      this.emit('rds-input-file:change', { files: this.files });
    }
    #error() {
      const maxMo = Number(this.getAttribute('max-size')) || 0;
      const accept = (this.getAttribute('accept') || '').split(',').map((s) => s.trim().toLowerCase()).filter(Boolean);
      for (const f of this.#files) {
        if (maxMo && f.size > maxMo * 1048576) return `« ${f.name} » dépasse ${maxMo} Mo.`;
        if (accept.length && !accept.some((a) => (a.startsWith('.') ? f.name.toLowerCase().endsWith(a) : a.endsWith('/*') ? f.type.startsWith(a.slice(0, -1)) : f.type === a)))
          return `Le format de « ${f.name} » n'est pas accepté.`;
      }
      if (this.required && !this.#files.length) return 'Veuillez ajouter un fichier.';
      return '';
    }
    #sync() {
      const list = this.$('#list');
      list.replaceChildren(...this.#files.map((f, i) => {
        const li = document.createElement('li');
        li.innerHTML = `<rds-icon name="file"></rds-icon><span class="name"></span><span class="size"></span><rds-icon-button size="sm" icon="x" data-index="${i}"></rds-icon-button>`;
        li.querySelector('.name').textContent = f.name;
        li.querySelector('.size').textContent = formatSize(f.size);
        li.querySelector('rds-icon-button').setAttribute('label', `Retirer ${f.name}`);
        return li;
      }));
      const data = new FormData();
      for (const f of this.#files) data.append(this.name || 'file', f);
      this.setFormValue(this.#files.length ? data : null);
      const message = this.#error();
      if (message) this.internals.setValidity(this.required && !this.#files.length ? { valueMissing: true } : { customError: true }, message, this.control);
      else this.internals.setValidity({});
      const show = !!message && this.#touched;
      this.setState('error', show);
      const err = this.$('#error');
      err.hidden = !show;
      err.textContent = show ? message : '';
    }
    beforeValidate() { this.#touched = true; this.#sync(); }
    onFormReset() { this.#files = []; this.#touched = false; this.#sync(); }
  }
  RotomecaInputFile.observedAttributes = [...BaseFormElement.observedAttributes, 'multiple', 'accept', 'max-size', 'button-text', 'drop-text'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Link
  // ════════════════════════════════════════════════════════════════════════════

  const LINK_CSS = `
:host { display: inline; }
a {
  --_line: 1px;
  display: inline; color: var(--ds-text-link); font: inherit; font-weight: inherit;
  text-decoration: none; border-radius: 2px;
  background-image: linear-gradient(currentColor, currentColor);
  background-repeat: no-repeat; background-position: 0 100%;
  background-size: 100% var(--_line);
  transition: background-size var(--_d-short) var(--_ease), color var(--_d-instant) var(--_ease);
  outline: 3px solid transparent; outline-offset: 2px;
}
a:hover { --_line: 2px; color: var(--ds-text-link-hover); }
a:visited { color: var(--ds-text-link-visited); }
:host([no-visited]) a:visited { color: var(--ds-text-link); }
a:focus-visible { outline-color: var(--ds-focus-ring-color); }
:host([variant='standalone']) a { font-weight: 600; background-size: 0 2px; }
:host([variant='standalone']) a:hover { background-size: 100% 2px; }
:host([variant='muted']) a { color: var(--ds-text-muted); }
:host([variant='muted']) a:hover { color: var(--ds-text-default); }
:host([size='sm']) a { font-size: 0.875rem; }
:host([size='lg']) a { font-size: 1.125rem; }
rds-icon { --ds-icon-size: 1em; vertical-align: -0.125em; margin-inline: 0.125em; transition: transform var(--_d-short) var(--_ease); }
a:hover #after { transform: translateX(2px); }
a:hover #ext { transform: translate(1px, -1px); }`;

  /** Lien : soulignement animé, lien externe signalé (icône + texte masqué), icônes. */
  class RotomecaLink extends BaseElement {
    static styles = LINK_CSS;
    static template = `<a id="a" part="link"><rds-icon id="before" hidden></rds-icon><slot></slot><rds-icon id="after" hidden></rds-icon><rds-icon id="ext" name="external-link" hidden></rds-icon><span class="sr-only" id="sr"></span></a>`;
    static shadowOptions = { mode: 'open', delegatesFocus: true };
    update() {
      const a = this.$('#a');
      const href = this.getAttribute('href');
      if (href === null) a.removeAttribute('href'); else a.href = href;
      const external = this.hasAttribute('external');
      a.target = external ? '_blank' : this.getAttribute('target') || '';
      if (external || a.target === '_blank') a.rel = 'noopener noreferrer'; else a.removeAttribute('rel');
      for (const n of ['download', 'hreflang', 'type']) { const v = this.getAttribute(n); if (v === null) a.removeAttribute(n); else a.setAttribute(n, v); }
      const cur = this.getAttribute('aria-current');
      if (cur) a.setAttribute('aria-current', cur); else a.removeAttribute('aria-current');
      const before = this.getAttribute('icon-before');
      const after = this.getAttribute('icon-after');
      this.$('#before').hidden = !before; if (before) this.$('#before').setAttribute('name', before);
      this.$('#after').hidden = !after; if (after) this.$('#after').setAttribute('name', after);
      this.$('#ext').hidden = !external;
      this.$('#sr').textContent = external ? ' (nouvelle fenêtre)' : '';
    }
  }
  RotomecaLink.observedAttributes = ['href', 'target', 'external', 'download', 'hreflang', 'type', 'icon-before', 'icon-after', 'aria-current', 'variant'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Tag
  // ════════════════════════════════════════════════════════════════════════════

  const TAG_CSS = `
:host { display: inline-flex; vertical-align: middle; }
.tag {
  position: relative; display: inline-flex; align-items: center; gap: 0.375rem;
  min-height: 2rem; padding: 0.25rem 0.75rem;
  font: inherit; font-size: 0.875rem; font-weight: 500; line-height: 1.25rem; white-space: nowrap;
  color: var(--ds-text-default); background: var(--ds-background-surface-variant);
  border: 1px solid var(--ds-border-subtle); border-radius: var(--ds-radius-full, 999px);
  text-decoration: none;
  transition: background-color var(--_d-instant) var(--_ease), color var(--_d-instant) var(--_ease), border-color var(--_d-instant) var(--_ease), transform var(--_d-short) var(--_ease);
  outline: 3px solid transparent; outline-offset: 0;
}
:host([size='sm']) .tag { min-height: 1.5rem; padding: 0.125rem 0.5rem; font-size: 0.75rem; }
button.tag, a.tag { cursor: pointer; }
button.tag:hover, a.tag:hover { background: var(--ds-background-surface-strong); }
button.tag:active, a.tag:active { transform: scale(0.96); }
.tag:focus-visible { outline-color: var(--ds-focus-ring-color); outline-offset: 2px; }
:host(:state(selected)) .tag { color: var(--ds-text-action-primary); background: var(--ds-control-checked); border-color: var(--ds-control-checked); box-shadow: 0 0 calc(var(--_fx-glow) * 12px) color-mix(in srgb, var(--ds-control-checked) calc(var(--_fx-glow) * 40%), transparent); }
:host(:state(selected)) .tag:hover { background: var(--ds-control-checked-hover); }
#check { --ds-icon-size: 1rem; width: 0; opacity: 0; transform: scale(0.5); margin-right: -0.375rem; transition: opacity var(--_d-short) var(--_ease), transform var(--_d-medium) var(--_ease-in); }
:host(:state(selected)) #check { width: 1rem; opacity: 1; transform: none; margin-right: 0; }
#icon { --ds-icon-size: 1rem; }
.close {
  display: none; place-items: center; width: 1.25rem; height: 1.25rem; margin: 0 -0.375rem 0 0; padding: 0;
  border: 0; border-radius: 50%; background: transparent; color: inherit; cursor: pointer;
}
.close:hover { background: var(--ds-background-surface-strong); }
.close:focus-visible { outline: 2px solid var(--ds-focus-ring-color); }
.close rds-icon { --ds-icon-size: 0.875rem; }
:host([dismissible]) .close { display: inline-grid; }
:host([disabled]) .tag { opacity: var(--ds-opacity-disabled, 0.55); cursor: not-allowed; }`;

  /** Tag : mot-clé statique, lien, sélectionnable (filtre) ou supprimable. */
  class RotomecaTag extends BaseElement {
    static styles = TAG_CSS;
    static shadowOptions = { mode: 'open', delegatesFocus: true };
    #kind = '';

    update() {
      const kind = this.hasAttribute('href') ? 'a' : this.hasAttribute('selectable') ? 'button' : 'span';
      if (kind !== this.#kind) {
        this.#kind = kind;
        this.renderRoot.querySelector('.tag')?.remove();
        const el = document.createElement(kind);
        el.className = 'tag';
        el.part = 'tag';
        el.innerHTML = `<rds-icon id="check" name="check"></rds-icon><rds-icon id="icon" hidden></rds-icon><slot></slot><button class="close" type="button" id="close"><rds-icon name="x"></rds-icon></button>`;
        if (kind === 'button') el.type = 'button';
        this.renderRoot.append(el);
      }
      const el = this.$('.tag');
      if (kind === 'a') el.href = this.getAttribute('href');
      if (kind === 'button') {
        el.setAttribute('aria-pressed', String(this.hasAttribute('selected')));
        el.disabled = this.hasAttribute('disabled');
      }
      this.setState('selected', kind === 'button' && this.hasAttribute('selected'));
      const icon = this.getAttribute('icon');
      this.$('#icon').hidden = !icon;
      if (icon) this.$('#icon').setAttribute('name', icon);
      this.$('#close').setAttribute('aria-label', `Retirer ${this.textContent.trim()}`);
    }
    onConnect() {
      this.listen(this.renderRoot, 'click', (e) => {
        const close = e.target.closest?.('#close');
        if (close) { e.stopPropagation(); this.dismiss(); return; }
        if (this.#kind === 'button' && !this.hasAttribute('disabled')) {
          this.toggleAttribute('selected');
          this.emit('rds-tag:toggle', { selected: this.hasAttribute('selected') });
        }
      });
      this.listen(this, 'keydown', (e) => { if ((e.key === 'Backspace' || e.key === 'Delete') && this.hasAttribute('dismissible')) this.dismiss(); });
    }
    /** Retire le tag (annulable via `rds-tag:dismiss`). */
    dismiss() {
      if (!this.emit('rds-tag:dismiss', { value: this.getAttribute('value') ?? this.textContent.trim() })) return;
      const done = () => this.remove();
      if (reducedMotion()) return done();
      this.animate([{ opacity: 1, transform: 'none' }, { opacity: 0, transform: 'scale(0.8)' }], { duration: 150, easing: 'cubic-bezier(0.3, 0, 0.8, 0.15)' }).onfinish = done;
    }
  }
  RotomecaTag.observedAttributes = ['href', 'selectable', 'selected', 'dismissible', 'icon', 'disabled', 'size'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Spinner & Progress
  // ════════════════════════════════════════════════════════════════════════════

  const SPINNER_CSS = `
:host { display: inline-flex; vertical-align: middle; --_s: 1.5rem; color: var(--ds-control-checked); }
:host([size='sm']) { --_s: 1rem; }
:host([size='lg']) { --_s: 2.5rem; }
:host([size='xl']) { --_s: 4rem; }
:host([inherit-color]) { color: inherit; }
svg { width: var(--_s); height: var(--_s); animation: rds-spin-rotate 1.4s linear infinite; filter: drop-shadow(0 0 calc(var(--_fx-glow) * 4px) color-mix(in srgb, currentColor calc(var(--_fx-glow) * 70%), transparent)); }
circle { fill: none; stroke: currentColor; stroke-width: 4; stroke-linecap: round; stroke-dasharray: 1 150; stroke-dashoffset: 0; animation: rds-spin-dash 1.4s var(--_ease) infinite; }
.track { stroke: currentColor; opacity: 0.16; animation: none; stroke-dasharray: none; }
@keyframes rds-spin-rotate { to { transform: rotate(360deg); } }
@keyframes rds-spin-dash { 0% { stroke-dasharray: 1 150; stroke-dashoffset: 0; } 50% { stroke-dasharray: 90 150; stroke-dashoffset: -35; } 100% { stroke-dasharray: 90 150; stroke-dashoffset: -124; } }
@media (prefers-reduced-motion: reduce) { svg { animation-duration: 2.8s; animation-iteration-count: infinite; } circle:not(.track) { animation: none; stroke-dasharray: 60 150; } }`;

  /** Indicateur de chargement circulaire (indéterminé). */
  class RotomecaSpinner extends BaseElement {
    static styles = SPINNER_CSS;
    static template = `<svg viewBox="0 0 50 50" aria-hidden="true"><circle class="track" cx="25" cy="25" r="20"></circle><circle cx="25" cy="25" r="20"></circle></svg><span class="sr-only" id="sr"></span>`;
    update() {
      const label = this.getAttribute('label');
      this.$('#sr').textContent = label || '';
      this.internals.role = label ? 'status' : null;
      if (!label) this.setAttribute('aria-hidden', 'true'); else this.removeAttribute('aria-hidden');
    }
  }
  RotomecaSpinner.observedAttributes = ['label'];

  const PROGRESS_CSS = `
:host { display: block; --_h: 0.5rem; --_fill: var(--ds-control-checked); }
:host([size='sm']) { --_h: 0.25rem; }
:host([size='lg']) { --_h: 0.75rem; }
:host([tone='success']) { --_fill: var(--ds-background-action-success); }
:host([tone='warning']) { --_fill: var(--ds-background-action-warning); }
:host([tone='danger']) { --_fill: var(--ds-background-action-danger); }
.head { display: flex; justify-content: space-between; gap: var(--ds-space-2, 0.5rem); margin-bottom: var(--ds-space-1-5, 0.375rem); font-size: 0.875rem; line-height: 1.25rem; }
.label { font-weight: 600; color: var(--ds-text-default); }
.value { font-variant-numeric: tabular-nums; color: var(--ds-text-muted); }
:host(:not(:state(has-head))) .head { display: none; }
.track { position: relative; height: var(--_h); overflow: hidden; border-radius: var(--ds-radius-full, 999px); background: var(--ds-background-surface-strong); }
.track { box-shadow: inset 0 0 0 0 transparent; }
.bar {
  position: absolute; inset: 0; border-radius: inherit; background: var(--_fill);
  transform-origin: left center; transform: scaleX(var(--_p, 0));
  transition: transform var(--_d-long) var(--_ease);
  box-shadow: 0 0 calc(var(--_fx-glow) * 10px) color-mix(in srgb, var(--_fill) calc(var(--_fx-glow) * 60%), transparent);
}
/* Rayures animées, découpées à la largeur remplie (non déformées par le scaleX). */
.stripes {
  position: absolute; inset: 0; overflow: hidden; border-radius: inherit; pointer-events: none;
  clip-path: inset(0 calc((1 - var(--_p, 0)) * 100%) 0 0);
  transition: clip-path var(--_d-long) var(--_ease);
  opacity: calc(var(--_fx-sweep) * 0.9);
}
.stripes::before {
  content: ''; position: absolute; top: 0; bottom: 0; left: -2rem; right: 0;
  background: repeating-linear-gradient(-45deg, rgba(255, 255, 255, 0.28) 0 0.5rem, transparent 0.5rem 1rem);
  animation: rds-stripes calc(var(--_fx-sweep) * 0.9s) linear infinite;
}
@keyframes rds-stripes { to { transform: translateX(1.414rem); } }
:host(:state(indeterminate)) .stripes { display: none; }
:host(:state(indeterminate)) .bar { width: 40%; transform: translateX(-100%); animation: rds-progress 1.6s var(--_ease) infinite; }
@keyframes rds-progress { to { transform: translateX(250%); } }
@media (prefers-reduced-motion: reduce) { :host(:state(indeterminate)) .bar { animation: none; width: 100%; transform: none; opacity: 0.5; } }
@media (forced-colors: active) { .bar { background: Highlight; } .track { border: 1px solid CanvasText; } }`;

  /** Barre de progression linéaire, déterminée (`value` / `max`) ou indéterminée. */
  class RotomecaProgress extends BaseElement {
    static styles = PROGRESS_CSS;
    static template = `<div class="head"><span class="label" id="label"><slot id="label-slot"></slot></span><span class="value" id="value"></span></div><div class="track" part="track"><div class="bar" part="bar"></div><div class="stripes"></div></div>`;
    update() {
      const raw = this.getAttribute('value');
      const max = Number(this.getAttribute('max')) || 100;
      const indeterminate = raw === null || raw === '';
      this.setState('indeterminate', indeterminate);
      const value = indeterminate ? 0 : Math.max(0, Math.min(max, Number(raw)));
      this.style.setProperty('--_p', String(value / max));
      const pct = Math.round((value / max) * 100);
      const showValue = this.hasAttribute('show-value') && !indeterminate;
      this.$('#value').textContent = showValue ? `${pct} %` : '';
      this.setState('has-head', hasContent(this.$('#label-slot')) || showValue);
      this.internals.role = 'progressbar';
      this.internals.ariaValueMin = '0';
      this.internals.ariaValueMax = String(max);
      this.internals.ariaValueNow = indeterminate ? null : String(value);
      this.internals.ariaValueText = indeterminate ? 'Chargement en cours' : `${pct} %`;
      this.internals.ariaLabel = this.getAttribute('label') || this.textContent.trim() || null;
    }
    slotChanged() { this.requestUpdate('slot'); }
  }
  RotomecaProgress.observedAttributes = ['value', 'max', 'show-value', 'label', 'tone', 'size'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Divider
  // ════════════════════════════════════════════════════════════════════════════

  const DIVIDER_CSS = `
:host { display: flex; align-items: center; gap: var(--ds-space-3, 0.75rem); margin-block: var(--_m, var(--ds-space-4, 1rem)); color: var(--ds-text-muted); font-size: 0.75rem; font-weight: 600; letter-spacing: 0.02em; }
.line { flex: 1; height: 1px; background: var(--ds-border-subtle); }
:host([strong]) .line { background: var(--ds-border-strong); }
.label:empty, :host(:not(:state(has-label))) .label, :host(:not(:state(has-label))) .line.end { display: none; }
:host([orientation='vertical']) { flex-direction: column; align-self: stretch; margin-block: 0; margin-inline: var(--_m, var(--ds-space-2, 0.5rem)); }
:host([orientation='vertical']) .line { width: 1px; height: auto; min-height: 1rem; }
:host([spacing='none']) { --_m: 0; }
:host([spacing='sm']) { --_m: var(--ds-space-2, 0.5rem); }
:host([spacing='lg']) { --_m: var(--ds-space-8, 2rem); }`;

  /** Séparateur horizontal ou vertical, avec libellé optionnel. */
  class RotomecaDivider extends BaseElement {
    static styles = DIVIDER_CSS;
    static template = `<span class="line" part="line"></span><span class="label"><slot id="s"></slot></span><span class="line end"></span>`;
    update() {
      this.setState('has-label', hasContent(this.$('#s')));
      this.internals.role = 'separator';
      this.internals.ariaOrientation = this.getAttribute('orientation') === 'vertical' ? 'vertical' : 'horizontal';
    }
    slotChanged() { this.requestUpdate('slot'); }
  }
  RotomecaDivider.observedAttributes = ['orientation'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Avatar
  // ════════════════════════════════════════════════════════════════════════════

  const AVATAR_TONES = ['brand', 'accent', 'success', 'warning', 'danger', 'neutral'];
  const AVATAR_CSS = `
:host { display: inline-flex; vertical-align: middle; --_s: 2.5rem; }
:host([size='xs']) { --_s: 1.5rem; } :host([size='sm']) { --_s: 2rem; } :host([size='lg']) { --_s: 3.5rem; } :host([size='xl']) { --_s: 5rem; }
.avatar {
  position: relative; width: var(--_s); height: var(--_s); flex: none;
  display: grid; place-items: center; border-radius: 50%;
  font-size: calc(var(--_s) * 0.4); font-weight: 600; line-height: 1; letter-spacing: 0.01em;
  color: var(--_fg); background: var(--_bg); user-select: none;
}
:host([shape='square']) .avatar { border-radius: calc(var(--_s) * 0.25); }
${AVATAR_TONES.map((t) => `.avatar[data-tone='${t}'] { --_bg: var(--ds-background-tone-${t}); --_fg: var(--ds-text-tone-${t}); }`).join('\n')}
img { position: absolute; inset: 0; width: 100%; height: 100%; object-fit: cover; border-radius: inherit; opacity: 0; transition: opacity var(--_d-long) var(--_ease); }
:host(:state(loaded)) img { opacity: 1; }
rds-icon { --ds-icon-size: calc(var(--_s) * 0.55); }
.status { position: absolute; right: 0; bottom: 0; width: calc(var(--_s) * 0.28); height: calc(var(--_s) * 0.28); min-width: 0.5rem; min-height: 0.5rem; border-radius: 50%; border: 2px solid var(--ds-body-background-color); display: none; }
:host([status]) .status { display: block; }
:host([status='online']) .status { background: var(--ds-background-action-success); }
.status::after { content: ''; position: absolute; inset: -2px; border-radius: 50%; background: inherit; opacity: 0; }
:host([status='online']) .status::after { animation: rds-pulse calc(var(--_fx-pulse) * 1.8s) var(--_ease) infinite; }
@keyframes rds-pulse { 0% { opacity: 0.7; transform: scale(1); } 100% { opacity: 0; transform: scale(2.6); } }
:host([status='away']) .status { background: var(--ds-background-action-warning); }
:host([status='busy']) .status { background: var(--ds-background-action-danger); }
:host([status='offline']) .status { background: var(--ds-border-strong); }`;

  /** Avatar : photo, initiales (couleur stable dérivée du nom) ou icône, avec statut. */
  class RotomecaAvatar extends BaseElement {
    static styles = AVATAR_CSS;
    static template = `<span class="avatar" part="avatar"><span id="initials"></span><rds-icon id="icon" name="user" hidden></rds-icon><img id="img" alt="" hidden /><span class="status" id="status"></span></span>`;
    onConnect() {
      const img = this.$('#img');
      this.listen(img, 'load', () => this.setState('loaded', true));
      this.listen(img, 'error', () => { this.setState('loaded', false); img.hidden = true; });
    }
    update() {
      const name = (this.getAttribute('name') || '').trim();
      const initials = name.split(/[\s-]+/).filter(Boolean).slice(0, 2).map((w) => w[0].toUpperCase()).join('');
      let hash = 0;
      for (const c of name) hash = (hash * 31 + c.charCodeAt(0)) >>> 0;
      this.$('.avatar').dataset.tone = this.getAttribute('tone') || (name ? AVATAR_TONES[hash % 5] : 'neutral');
      this.$('#initials').textContent = initials;
      this.$('#icon').hidden = !!initials;
      const src = this.getAttribute('src');
      const img = this.$('#img');
      if (src) { if (img.getAttribute('src') !== src) { this.setState('loaded', false); img.hidden = false; img.src = src; } }
      else { img.hidden = true; img.removeAttribute('src'); }
      const statusLabel = { online: 'en ligne', away: 'absent', busy: 'occupé', offline: 'hors ligne' }[this.getAttribute('status')];
      this.internals.role = 'img';
      this.internals.ariaLabel = [name || 'Utilisateur', statusLabel].filter(Boolean).join(', ');
    }
  }
  RotomecaAvatar.observedAttributes = ['name', 'src', 'status', 'tone', 'size', 'shape'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Segmented control (atome de choix)
  // ════════════════════════════════════════════════════════════════════════════

  const SEGMENTED_CSS = `
:host { display: inline-flex; vertical-align: middle; width: fit-content; max-width: 100%; --_n: 1; --_i: 0; }
:host([full]) { display: flex; width: auto; }
.group {
  position: relative; display: grid; grid-auto-flow: column; grid-auto-columns: 1fr; width: 100%;
  padding: 0.25rem; gap: 0; border-radius: var(--ds-radius-full, 999px);
  background: var(--ds-background-surface-variant); box-shadow: inset 0 0 0 1px var(--ds-border-subtle);
}
.thumb {
  position: absolute; top: 0.25rem; bottom: 0.25rem; left: 0.25rem;
  width: calc((100% - 0.5rem) / var(--_n));
  border-radius: var(--ds-radius-full, 999px);
  background: var(--ds-background-surface); box-shadow: var(--ds-shadow-1), 0 0 calc(var(--_fx-glow) * 14px) color-mix(in srgb, var(--ds-control-checked) calc(var(--_fx-glow) * 30%), transparent), inset 0 0 0 calc(var(--_fx-glow) * 1px) color-mix(in srgb, var(--ds-control-checked) calc(var(--_fx-glow) * 60%), transparent);
  transform: translateX(calc(var(--_i) * 100%));
  transition: transform var(--_d-long) var(--_ease-pop);
}
:host(:state(empty)) .thumb { opacity: 0; }
button {
  position: relative; z-index: 1; display: inline-flex; align-items: center; justify-content: center; gap: 0.375rem;
  min-height: 2rem; padding: 0.25rem 0.875rem;
  font: inherit; font-size: 0.875rem; font-weight: 600; white-space: nowrap;
  color: var(--ds-text-muted); background: transparent; border: 0; border-radius: var(--ds-radius-full, 999px); cursor: pointer;
  transition: color var(--_d-medium) var(--_ease);
  outline: 3px solid transparent; outline-offset: -1px;
}
button:hover { color: var(--ds-text-default); }
button[aria-checked='true'] { color: var(--ds-text-action-tertiary); }
button:focus-visible { outline-color: var(--ds-focus-ring-color); }
button:disabled { opacity: var(--ds-opacity-disabled, 0.55); cursor: not-allowed; }
:host([size='lg']) button { min-height: 2.5rem; padding-inline: 1.125rem; font-size: 0.9375rem; }
rds-icon { --ds-icon-size: 1.125rem; }
:host(:state(disabled)) { opacity: var(--ds-opacity-disabled, 0.55); pointer-events: none; }
@media (forced-colors: active) { .thumb { border: 2px solid Highlight; } }`;

  /**
   * Contrôle segmenté : choix exclusif parmi 2 à 5 options courtes (vue, période, thème).
   * Options en enfants `<option value data-icon>`. Associé aux formulaires.
   */
  class RotomecaSegmentedControl extends BaseFormElement {
    static styles = SEGMENTED_CSS;
    static upgradeProperties = ['value'];
    static template = `<div class="group" role="radiogroup" part="group"><span class="thumb" part="thumb"></span></div><slot hidden></slot>`;
    #value = null;
    #initial = null;
    #observer = null;

    get value() { return this.#value ?? ''; }
    set value(v) { this.#select(String(v), false); }

    onConnect() {
      this.#observer = new MutationObserver(() => this.#render());
      this.#observer.observe(this, { childList: true, subtree: true, characterData: true, attributeFilter: ['value', 'disabled', 'selected', 'data-icon', 'data-icon-only', 'label'] });
      const group = this.$('.group');
      this.listen(group, 'click', (e) => { const b = e.target.closest('button'); if (b && !b.disabled) this.#select(b.dataset.value, true); });
      this.listen(group, 'keydown', (e) => {
        const dir = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[e.key];
        if (!dir) return;
        e.preventDefault();
        const buttons = [...group.querySelectorAll('button:not(:disabled)')];
        const i = buttons.findIndex((b) => b.dataset.value === this.#value);
        const next = buttons[(i + dir + buttons.length) % buttons.length];
        next.focus();
        this.#select(next.dataset.value, true);
      });
    }
    onDisconnect() { this.#observer?.disconnect(); }
    update() { this.#render(); }
    #options() { return [...this.querySelectorAll(':scope > option')]; }
    #render() {
      const options = this.#options();
      if (this.#value === null) {
        const sel = options.find((o) => o.selected || o.hasAttribute('selected')) || options[0];
        this.#value = this.getAttribute('value') ?? (sel ? sel.value : null);
        this.#initial = this.#value;
      }
      const group = this.$('.group');
      group.querySelectorAll('button').forEach((b) => b.remove());
      for (const o of options) {
        const b = document.createElement('button');
        b.type = 'button';
        b.setAttribute('role', 'radio');
        b.dataset.value = o.value;
        b.disabled = o.disabled || this.effectivelyDisabled;
        const icon = o.dataset.icon;
        if (icon) { const i = document.createElement('rds-icon'); i.setAttribute('name', icon); b.append(i); }
        const t = o.textContent.trim();
        if (t && !o.hasAttribute('data-icon-only')) b.append(t);
        if (o.hasAttribute('data-icon-only') || !t) b.setAttribute('aria-label', o.getAttribute('label') || t);
        group.append(b);
      }
      group.setAttribute('aria-label', this.getAttribute('label') || '');
      this.#paint();
    }
    #paint() {
      const buttons = [...this.$('.group').querySelectorAll('button')];
      const i = buttons.findIndex((b) => b.dataset.value === this.#value);
      buttons.forEach((b, j) => { b.setAttribute('aria-checked', String(j === i)); b.tabIndex = j === (i < 0 ? 0 : i) ? 0 : -1; });
      this.style.setProperty('--_n', String(Math.max(1, buttons.length)));
      this.style.setProperty('--_i', String(Math.max(0, i)));
      this.setState('empty', i < 0);
      this.setState('disabled', this.effectivelyDisabled);
      this.setFormValue(this.#value);
    }
    #select(v, notify) {
      if (v === this.#value) return;
      this.#value = v;
      this.#paint();
      if (notify) {
        this.dispatchEvent(new Event('input', { bubbles: true, composed: true }));
        this.dispatchEvent(new Event('change', { bubbles: true }));
        this.emit('rds-segmented-control:change', { value: v });
      }
    }
    onFormReset() { this.#value = this.#initial; this.#paint(); }
  }
  RotomecaSegmentedControl.observedAttributes = [...BaseFormElement.observedAttributes, 'label'];

  // ════════════════════════════════════════════════════════════════════════════
  //  MOLÉCULES
  // ════════════════════════════════════════════════════════════════════════════

  const ALERT_TYPES = {
    info: { icon: 'info', tone: 'brand' },
    success: { icon: 'circle-check', tone: 'success' },
    warning: { icon: 'triangle-alert', tone: 'warning' },
    error: { icon: 'circle-alert', tone: 'danger' },
  };

  const ALERT_CSS = `
:host { display: block; }
.alert {
  --_bg: var(--ds-background-tone-brand); --_fg: var(--ds-text-tone-brand);
  position: relative; display: grid; grid-template-columns: auto 1fr auto; gap: var(--ds-space-3, 0.75rem);
  align-items: start; padding: var(--ds-space-4, 1rem);
  color: var(--ds-text-default); background: var(--_bg);
  border-radius: var(--ds-radius-lg, 1rem);
  box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--_fg) 18%, transparent);
}
${Object.entries(ALERT_TYPES).map(([k, v]) => `.alert[data-type='${k}'] { --_bg: var(--ds-background-tone-${v.tone}); --_fg: var(--ds-text-tone-${v.tone}); }`).join('\n')}
.icon { color: var(--_fg); --ds-icon-size: 1.5rem; }
.body { min-width: 0; display: grid; gap: 0.25rem; padding-top: 0.125rem; }
.title { font-weight: 700; line-height: 1.5rem; color: var(--_fg); }
:host(:not(:state(has-title))) .title { display: none; }
.text { line-height: 1.5rem; }
.actions { display: flex; flex-wrap: wrap; gap: var(--ds-space-2, 0.5rem); margin-top: var(--ds-space-2, 0.5rem); }
:host(:not(:state(has-actions))) .actions { display: none; }
#close { display: none; margin: -0.375rem -0.375rem 0 0; color: var(--_fg); }
:host([dismissible]) #close { display: inline-flex; }
:host([size='sm']) .alert { padding: var(--ds-space-2, 0.5rem) var(--ds-space-3, 0.75rem); gap: var(--ds-space-2, 0.5rem); }
:host([size='sm']) .icon { --ds-icon-size: 1.25rem; }
:host([variant='banner']) .alert { border-radius: 0; box-shadow: none; padding-inline: max(var(--ds-space-4, 1rem), calc((100% - var(--_max, 72rem)) / 2)); align-items: center; }
:host([variant='banner']) .body { padding-top: 0; }`;

  /** Alerte : information, succès, avertissement ou erreur, avec titre, actions, fermeture ; variante bandeau. */
  class RotomecaAlert extends BaseElement {
    static styles = ALERT_CSS;
    static template = `<div class="alert" part="alert"><rds-icon class="icon" id="icon"></rds-icon><div class="body"><div class="title" id="title"><span id="title-text"></span><slot name="title" id="title-slot"></slot></div><div class="text"><slot></slot></div><div class="actions"><slot name="actions" id="actions"></slot></div></div><rds-icon-button id="close" icon="x" size="sm" label="Fermer"></rds-icon-button></div>`;
    onConnect() { this.listen(this.$('#close'), 'click', () => this.close()); }
    update() {
      const type = ALERT_TYPES[this.getAttribute('type')] ? this.getAttribute('type') : 'info';
      this.$('.alert').dataset.type = type;
      this.$('#icon').setAttribute('name', this.getAttribute('icon') || ALERT_TYPES[type].icon);
      this.$('#title-text').textContent = this.getAttribute('heading') || '';
      this.setState('has-title', !!this.getAttribute('heading') || hasContent(this.$('#title-slot')));
      this.setState('has-actions', hasContent(this.$('#actions')));
      this.internals.role = type === 'error' || type === 'warning' ? 'alert' : 'status';
      this.$('#close').setAttribute('label', this.getAttribute('close-label') || 'Fermer');
    }
    slotChanged() { this.requestUpdate('slot'); }
    /** Ferme l'alerte (annulable via `rds-alert:close`). */
    close() {
      if (!this.emit('rds-alert:close')) return;
      const done = () => { this.hidden = true; };
      if (reducedMotion()) return done();
      this.animate([{ opacity: 1, transform: 'none' }, { opacity: 0, transform: 'translateY(-6px)' }], { duration: 200, easing: 'cubic-bezier(0.3, 0, 0.8, 0.15)' }).onfinish = done;
    }
  }
  RotomecaAlert.observedAttributes = ['type', 'heading', 'icon', 'dismissible', 'close-label'];

  const CALLOUT_CSS = `
:host { display: block; }
.callout {
  --_bg: var(--ds-background-tone-brand); --_fg: var(--ds-text-tone-brand);
  display: grid; gap: var(--ds-space-3, 0.75rem);
  padding: var(--ds-space-6, 1.5rem); border-radius: var(--ds-radius-xl, 1.75rem);
  background: var(--_bg); color: var(--ds-text-default);
}
${TONES.map((t) => `.callout[data-tone='${t}'] { --_bg: var(--ds-background-tone-${t}); --_fg: var(--ds-text-tone-${t}); }`).join('\n')}
.head { display: flex; align-items: center; gap: var(--ds-space-3, 0.75rem); }
.badge { display: grid; place-items: center; width: 2.5rem; height: 2.5rem; flex: none; border-radius: 50%; background: var(--_fg); color: var(--_bg); }
.badge rds-icon { --ds-icon-size: 1.25rem; }
:host(:not([icon])) .badge { display: none; }
.title { margin: 0; font-family: var(--font-display, inherit); font-size: 1.375rem; line-height: 1.75rem; font-weight: 600; color: var(--_fg); }
:host(:not(:state(has-title))) .title { display: none; }
.text { line-height: 1.5rem; font-size: 1.0625rem; }
.actions { display: flex; flex-wrap: wrap; gap: var(--ds-space-2, 0.5rem); margin-top: var(--ds-space-1, 0.25rem); }
:host(:not(:state(has-actions))) .actions { display: none; }`;

  /** Mise en avant : un contenu important dans le fil d'une page (fond teinté, titre, actions). */
  class RotomecaCallout extends BaseElement {
    static styles = CALLOUT_CSS;
    static template = `<div class="callout" part="callout"><div class="head"><span class="badge"><rds-icon id="icon"></rds-icon></span><p class="title fx-cursor" id="title"><span id="title-text"></span><slot name="title" id="title-slot"></slot></p></div><div class="text"><slot></slot></div><div class="actions"><slot name="actions" id="actions"></slot></div></div>`;
    update() {
      const tone = TONES.includes(this.getAttribute('tone')) ? this.getAttribute('tone') : 'brand';
      this.$('.callout').dataset.tone = tone;
      const icon = this.getAttribute('icon');
      if (icon) this.$('#icon').setAttribute('name', icon);
      this.$('#title-text').textContent = this.getAttribute('heading') || '';
      this.setState('has-title', !!this.getAttribute('heading') || hasContent(this.$('#title-slot')));
      this.setState('has-actions', hasContent(this.$('#actions')));
    }
    slotChanged() { this.requestUpdate('slot'); }
  }
  RotomecaCallout.observedAttributes = ['tone', 'icon', 'heading'];

  const QUOTE_CSS = `
:host { display: block; }
figure { margin: 0; display: grid; gap: var(--ds-space-4, 1rem); }
.mark { --ds-icon-size: 2rem; color: var(--ds-text-action-secondary-button); }
blockquote { margin: 0; font-family: var(--font-display, inherit); font-size: 1.5rem; line-height: 2rem; font-weight: 500; color: var(--ds-text-default); }
:host([size='sm']) blockquote { font-size: 1.125rem; line-height: 1.75rem; }
figcaption { display: flex; align-items: center; gap: var(--ds-space-3, 0.75rem); }
.who { display: grid; }
.author { font-weight: 700; }
.source { font-size: 0.875rem; color: var(--ds-text-muted); }
.source a { color: inherit; }
:host(:not(:state(has-caption))) figcaption { display: none; }`;

  /** Citation : texte mis en exergue, auteur, source et avatar optionnel. */
  class RotomecaQuote extends BaseElement {
    static styles = QUOTE_CSS;
    static template = `<figure part="figure"><rds-icon class="mark" name="quote"></rds-icon><blockquote id="bq"><slot></slot></blockquote><figcaption><slot name="avatar"></slot><span class="who"><span class="author" id="author"></span><span class="source" id="source"></span></span></figcaption></figure>`;
    update() {
      const author = this.getAttribute('author') || '';
      const source = this.getAttribute('source') || '';
      const cite = this.getAttribute('cite');
      this.$('#author').textContent = author;
      const s = this.$('#source');
      s.textContent = '';
      if (source) {
        if (cite) { const a = document.createElement('a'); a.href = cite; a.textContent = source; s.append(a); }
        else s.textContent = source;
      }
      if (cite) this.$('#bq').setAttribute('cite', cite);
      this.setState('has-caption', !!(author || source));
    }
  }
  RotomecaQuote.observedAttributes = ['author', 'source', 'cite'];

  const CARD_CSS = `
:host { display: block; }
.card {
  position: relative; height: 100%; display: flex; flex-direction: column; overflow: hidden;
  border-radius: var(--ds-radius-lg, 1rem);
  background: var(--ds-background-surface); color: var(--ds-text-default);
  box-shadow: inset 0 0 0 1px var(--ds-border-subtle);
  transition: transform var(--_d-medium) var(--_ease), box-shadow var(--_d-medium) var(--_ease), background-color var(--_d-medium) var(--_ease);
}
:host([variant='filled']) .card { background: var(--ds-background-surface-variant); box-shadow: none; }
:host([variant='elevated']) .card { box-shadow: var(--ds-shadow-1); }
:host(:state(link)) .card:hover { transform: translateY(-2px); box-shadow: var(--ds-shadow-2), inset 0 0 0 1px var(--ds-border-subtle), 0 0 calc(var(--_fx-glow) * 28px) color-mix(in srgb, var(--ds-input-ring-1) calc(var(--_fx-glow) * 25%), transparent); }
.card::before {
  content: ''; position: absolute; inset: 0; z-index: 3; padding: 2px; border-radius: inherit; pointer-events: none;
  background: conic-gradient(from var(--rds-input-angle, 0deg), var(--ds-input-ring-1), var(--ds-input-ring-2), var(--ds-input-ring-3), var(--ds-input-ring-4), var(--ds-input-ring-1));
  -webkit-mask: linear-gradient(#000 0 0) content-box, linear-gradient(#000 0 0); -webkit-mask-composite: xor;
  mask: linear-gradient(#000 0 0) content-box exclude, linear-gradient(#000 0 0);
  opacity: 0; transition: opacity var(--_d-long) var(--_ease);
}
:host(:state(link)) .card:hover::before, :host(:state(link)) .card:focus-within::before { opacity: var(--_fx-border); animation: rds-card-spin calc(var(--_fx-border) * 3s) linear infinite; }
@keyframes rds-card-spin { to { --rds-input-angle: 360deg; } }
:host(:state(link)) .card:active { transform: translateY(0) scale(0.995); }
:host(:state(link)) .card:focus-within { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 2px; }
.media { position: relative; overflow: hidden; }
:host(:not(:state(has-media))) .media { display: none; }
::slotted([slot='media']) { display: block; width: 100%; transition: transform 600ms var(--_ease); }
:host(:state(link)) .card:hover ::slotted([slot='media']) { transform: scale(1.03); }
.content { flex: 1; display: flex; flex-direction: column; gap: var(--ds-space-2, 0.5rem); padding: var(--ds-space-6, 1.5rem); }
.tags { display: flex; flex-wrap: wrap; gap: var(--ds-space-2, 0.5rem); }
:host(:not(:state(has-tags))) .tags { display: none; }
.title { margin: 0; font-family: var(--font-display, inherit); font-size: 1.25rem; line-height: 1.75rem; font-weight: 600; }
.title a { color: inherit; text-decoration: none; outline: none; }
.title a::after { content: ''; position: absolute; inset: 0; z-index: 1; }
:host(:state(link)) .card:hover .title a { text-decoration: underline; text-underline-offset: 3px; }
.desc { color: var(--ds-text-muted); line-height: 1.5rem; }
.meta { font-size: 0.875rem; color: var(--ds-text-muted); }
:host(:not(:state(has-meta))) .meta { display: none; }
.footer { display: flex; align-items: center; flex-wrap: wrap; gap: var(--ds-space-2, 0.5rem); padding: 0 var(--ds-space-6, 1.5rem) var(--ds-space-6, 1.5rem); margin-top: auto; position: relative; z-index: 2; }
:host(:not(:state(has-footer))) .footer { display: none; }
.arrow { position: absolute; right: var(--ds-space-6, 1.5rem); bottom: var(--ds-space-6, 1.5rem); color: var(--ds-text-action-tertiary); transition: transform var(--_d-medium) var(--_ease); }
:host(:not(:state(link))) .arrow, :host(:state(has-footer)) .arrow { display: none; }
:host(:state(link)) .card:hover .arrow { transform: translateX(4px); }
:host(:state(link)) .content { padding-bottom: calc(var(--ds-space-6, 1.5rem) + 1.75rem); }
:host([orientation='horizontal']) .card { flex-direction: row; }
:host([orientation='horizontal']) .media { flex: 0 0 40%; }
:host([orientation='horizontal']) ::slotted([slot='media']) { height: 100%; }
:host([size='sm']) .content { padding: var(--ds-space-4, 1rem); }
:host([size='sm']) .title { font-size: 1.0625rem; line-height: 1.5rem; }
:host([variant='tile']) .card { text-align: center; align-items: center; }
:host([variant='tile']) .content { align-items: center; }
@media (prefers-reduced-motion: reduce) { :host(:state(link)) .card:hover { transform: none; } }`;

  /** Carte : média, tags, titre, description, métadonnées, actions ; carte entièrement cliquable avec `href`. */
  class RotomecaCard extends BaseElement {
    static styles = CARD_CSS;
    static template = `<article class="card" part="card"><div class="media"><slot name="media" id="media"></slot></div><div class="content"><div class="tags"><slot name="tags" id="tags"></slot></div><h3 class="title" id="title"></h3><div class="desc"><slot></slot></div><div class="meta"><slot name="meta" id="meta"></slot></div></div><div class="footer"><slot name="actions" id="actions"></slot></div><rds-icon class="arrow" name="arrow-right"></rds-icon></article>`;
    update() {
      const href = this.getAttribute('href');
      const title = this.$('#title');
      const text = this.getAttribute('heading') || '';
      title.replaceChildren();
      if (href) { const a = document.createElement('a'); a.href = href; a.textContent = text; title.append(a); }
      else title.textContent = text;
      title.hidden = !text;
      const level = Math.min(6, Math.max(2, Number(this.getAttribute('level')) || 3));
      title.setAttribute('role', 'heading');
      title.setAttribute('aria-level', String(level));
      this.setState('link', !!href);
      for (const k of ['media', 'tags', 'meta', 'actions']) this.setState(k === 'actions' ? 'has-footer' : `has-${k}`, hasContent(this.$('#' + k)));
    }
    slotChanged() { this.requestUpdate('slot'); }
  }
  RotomecaCard.observedAttributes = ['href', 'heading', 'level', 'variant', 'orientation'];

  // ── Fil d'Ariane (light DOM) ─────────────────────────────────────────────────

  const BREADCRUMB_CSS = `
rds-breadcrumb { display: block; font-size: 0.875rem; line-height: 1.25rem; color: var(--ds-text-muted); }
rds-breadcrumb ol { display: flex; flex-wrap: wrap; align-items: center; gap: 0.25rem; margin: 0; padding: 0; list-style: none; }
rds-breadcrumb li { display: inline-flex; align-items: center; gap: 0.25rem; }
rds-breadcrumb li > rds-icon { --ds-icon-size: 1rem; color: var(--ds-text-muted); }
rds-breadcrumb a { color: var(--ds-text-muted); text-decoration: underline; text-decoration-color: transparent; text-underline-offset: 3px; border-radius: 2px; transition: color var(--_d, 100ms), text-decoration-color 150ms; }
rds-breadcrumb a:hover { color: var(--ds-text-default); text-decoration-color: currentColor; }
rds-breadcrumb a:focus-visible { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 2px; }
rds-breadcrumb [aria-current='page'] { color: var(--ds-text-default); font-weight: 600; text-decoration: none; pointer-events: none; }
rds-breadcrumb .rds-bc-more { font: inherit; color: var(--ds-text-muted); background: none; border: 0; padding: 0 0.25rem; border-radius: 4px; cursor: pointer; text-decoration: underline; text-underline-offset: 3px; }
rds-breadcrumb .rds-bc-more:focus-visible { outline: 3px solid var(--ds-focus-ring-color); }
rds-breadcrumb li.rds-bc-hidden { display: none; }`;

  /** Fil d'Ariane : liens enfants mis en liste, page courante, repli des niveaux intermédiaires. */
  class RotomecaBreadcrumb extends BaseElement {
    static light = true;
    onConnect() {
      adoptGlobal('breadcrumb', BREADCRUMB_CSS);
      this.internals.role = 'navigation';
      this.internals.ariaLabel = this.getAttribute('label') || "Vous êtes ici :";
      whenParsed(this, () => this.#build());
    }
    #build() {
      if (!this.querySelector(':scope > ol')) {
        const items = [...this.children].filter((c) => c.matches('a, span'));
        const ol = document.createElement('ol');
        items.forEach((item, i) => {
          const li = document.createElement('li');
          if (i > 0) { const sep = document.createElement('rds-icon'); sep.setAttribute('name', 'chevron-right'); li.append(sep); }
          li.append(item);
          ol.append(li);
        });
        const last = items[items.length - 1];
        if (last && !last.hasAttribute('aria-current')) last.setAttribute('aria-current', 'page');
        this.append(ol);
      }
      this.#collapse();
    }
    #collapse() {
      const max = Number(this.getAttribute('max')) || 0;
      const lis = [...this.querySelectorAll(':scope > ol > li')];
      if (!max || lis.length <= max || this.querySelector('.rds-bc-more')) return;
      const hidden = lis.slice(1, lis.length - (max - 1));
      hidden.forEach((li) => li.classList.add('rds-bc-hidden'));
      const li = document.createElement('li');
      li.innerHTML = '<rds-icon name="chevron-right"></rds-icon><button type="button" class="rds-bc-more" aria-label="Afficher tout le fil d\'Ariane">…</button>';
      lis[0].after(li);
      li.querySelector('button').addEventListener('click', () => {
        hidden.forEach((h) => h.classList.remove('rds-bc-hidden'));
        li.remove();
        hidden[0]?.querySelector('a')?.focus();
      });
    }
  }

  // ── Pagination ────────────────────────────────────────────────────────────────

  const PAGINATION_CSS = `
:host { display: block; }
ul { display: flex; flex-wrap: wrap; align-items: center; gap: 0.25rem; margin: 0; padding: 0; list-style: none; }
.page, .nav {
  display: inline-flex; align-items: center; justify-content: center; gap: 0.25rem;
  min-width: 2.5rem; height: 2.5rem; padding: 0 0.75rem;
  font: inherit; font-weight: 600; font-variant-numeric: tabular-nums; text-decoration: none;
  color: var(--ds-text-default); background: transparent; border: 0; border-radius: var(--ds-radius-full, 999px); cursor: pointer;
  transition: background-color var(--_d-instant) var(--_ease), color var(--_d-instant) var(--_ease), transform var(--_d-short) var(--_ease);
  outline: 3px solid transparent; outline-offset: 0;
}
.page:hover, .nav:hover { background: var(--ds-background-action-tertiary-hover); }
.page:active, .nav:active { transform: scale(0.94); }
.page:focus-visible, .nav:focus-visible { outline-color: var(--ds-focus-ring-color); outline-offset: 2px; }
.page[aria-current='page'] { color: var(--ds-text-action-primary); background: var(--ds-background-action-primary); box-shadow: 0 0 calc(var(--_fx-glow) * 16px) color-mix(in srgb, var(--ds-background-action-primary) calc(var(--_fx-glow) * 50%), transparent); animation: rds-page-pop calc(var(--_fx-glow) * 300ms) var(--_ease-pop); }
@keyframes rds-page-pop { from { transform: scale(0.8); } }
.nav[aria-disabled='true'] { opacity: var(--ds-opacity-disabled, 0.55); pointer-events: none; }
.nav { color: var(--ds-text-action-tertiary); }
.ellipsis { min-width: 2rem; text-align: center; color: var(--ds-text-muted); }
rds-icon { --ds-icon-size: 1.25rem; }
:host([size='sm']) .page, :host([size='sm']) .nav { min-width: 2rem; height: 2rem; padding: 0 0.5rem; font-size: 0.875rem; }
.label-text { display: inline; }
:host([compact]) .label-text { display: none; }`;

  /** Pagination : pages, ellipses, précédent / suivant, première / dernière ; boutons ou liens (`href="?page={page}"`). */
  class RotomecaPagination extends BaseElement {
    static styles = PAGINATION_CSS;
    static template = `<nav id="nav" part="nav"><ul id="list"></ul></nav>`;
    get page() { return Math.min(this.total, Math.max(1, Number(this.getAttribute('page')) || 1)); }
    set page(v) { this.setAttribute('page', String(v)); }
    get total() { return Math.max(1, Number(this.getAttribute('total')) || 1); }
    onConnect() {
      this.listen(this.$('#list'), 'click', (e) => {
        const el = e.target.closest('[data-page]');
        if (!el || el.getAttribute('aria-disabled') === 'true') return;
        const page = Number(el.dataset.page);
        if (!this.emit('rds-pagination:change', { page })) { e.preventDefault(); return; }
        if (!this.getAttribute('href')) { this.page = page; queueMicrotask(() => this.$(`[data-page="${page}"][aria-current]`)?.focus()); }
      });
    }
    #pages() {
      const { page, total } = this;
      const sib = Math.max(0, Number(this.getAttribute('siblings') ?? 1));
      const set = new Set([1, total]);
      for (let i = page - sib; i <= page + sib; i++) if (i >= 1 && i <= total) set.add(i);
      const sorted = [...set].sort((a, b) => a - b);
      const out = [];
      sorted.forEach((p, i) => {
        if (i && p - sorted[i - 1] === 2) out.push(p - 1);
        else if (i && p - sorted[i - 1] > 2) out.push('…');
        out.push(p);
      });
      return out;
    }
    update() {
      const { page, total } = this;
      const href = this.getAttribute('href');
      const make = (p, cls, content, label, disabled = false, current = false) => {
        const el = document.createElement(href && !disabled ? 'a' : 'button');
        el.className = cls;
        el.dataset.page = String(p);
        if (href && !disabled) el.href = href.replace('{page}', String(p));
        else el.type = 'button';
        if (label) el.setAttribute('aria-label', label);
        if (disabled) el.setAttribute('aria-disabled', 'true');
        if (current) el.setAttribute('aria-current', 'page');
        el.innerHTML = content;
        const li = document.createElement('li');
        li.append(el);
        return li;
      };
      const items = [];
      if (!this.hasAttribute('no-ends')) items.push(make(1, 'nav', '<rds-icon name="chevrons-left"></rds-icon>', 'Première page', page === 1));
      items.push(make(page - 1, 'nav', '<rds-icon name="chevron-left"></rds-icon><span class="label-text">Précédente</span>', 'Page précédente', page === 1));
      for (const p of this.#pages()) {
        if (p === '…') { const li = document.createElement('li'); li.className = 'ellipsis'; li.textContent = '…'; li.setAttribute('aria-hidden', 'true'); items.push(li); }
        else items.push(make(p, 'page', String(p), `Page ${p}`, false, p === page));
      }
      items.push(make(page + 1, 'nav', '<span class="label-text">Suivante</span><rds-icon name="chevron-right"></rds-icon>', 'Page suivante', page === total));
      if (!this.hasAttribute('no-ends')) items.push(make(total, 'nav', '<rds-icon name="chevrons-right"></rds-icon>', 'Dernière page', page === total));
      this.$('#list').replaceChildren(...items);
      this.$('#nav').setAttribute('aria-label', this.getAttribute('label') || 'Pagination');
    }
  }
  RotomecaPagination.observedAttributes = ['page', 'total', 'siblings', 'href', 'label', 'no-ends'];

  // ── Onglets ───────────────────────────────────────────────────────────────────

  const TABS_CSS = `
:host { display: block; }
.bar { position: relative; display: flex; gap: 0.25rem; overflow-x: auto; scrollbar-width: none; box-shadow: inset 0 -1px 0 var(--ds-border-subtle); }
:host([full]) .bar button { flex: 1; }
button {
  position: relative; display: inline-flex; align-items: center; justify-content: center; gap: 0.5rem;
  min-height: 3rem; padding: 0 var(--ds-space-4, 1rem);
  font: inherit; font-weight: 600; white-space: nowrap;
  color: var(--ds-text-muted); background: transparent; border: 0; border-radius: var(--ds-input-radius, 0.625rem) var(--ds-input-radius, 0.625rem) 0 0;
  cursor: pointer; outline: 3px solid transparent; outline-offset: -3px;
  transition: color var(--_d-instant) var(--_ease), background-color var(--_d-instant) var(--_ease);
}
button:hover { color: var(--ds-text-default); background: var(--ds-background-action-tertiary-hover); }
button[aria-selected='true'] { color: var(--ds-text-action-tertiary); }
button:focus-visible { outline-color: var(--ds-focus-ring-color); }
button:disabled { opacity: var(--ds-opacity-disabled, 0.55); cursor: not-allowed; }
button rds-icon { --ds-icon-size: 1.25rem; }
.indicator {
  position: absolute; left: 0; bottom: 0; height: 3px; width: 1px;
  background: var(--ds-control-checked); border-radius: 3px 3px 0 0;
  background-image: linear-gradient(90deg, color-mix(in srgb, var(--ds-input-ring-1) calc(var(--_fx-border) * 100%), var(--ds-control-checked)), color-mix(in srgb, var(--ds-input-ring-2) calc(var(--_fx-border) * 100%), var(--ds-control-checked)), color-mix(in srgb, var(--ds-input-ring-3) calc(var(--_fx-border) * 100%), var(--ds-control-checked)));
  transform-origin: left center; transform: translateX(var(--_x, 0)) scaleX(var(--_w, 0));
  transition: transform var(--_d-long) var(--_ease);
}
.panels { padding-top: var(--ds-space-4, 1rem); }
::slotted(rds-tab-panel) { display: block; outline: none; }
::slotted(rds-tab-panel[hidden]) { display: none; }
::slotted(rds-tab-panel:focus-visible) { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 4px; border-radius: 4px; }
:host([variant='pills']) .bar { box-shadow: none; gap: 0.5rem; }
:host([variant='pills']) button { min-height: 2.5rem; border-radius: var(--ds-radius-full, 999px); }
:host([variant='pills']) button[aria-selected='true'] { color: var(--ds-text-action-primary); background: var(--ds-background-action-primary); }
:host([variant='pills']) .indicator { display: none; }`;

  /** Onglets : barre générée depuis les `rds-tab-panel` enfants (`label`, `icon`), indicateur animé, flèches clavier. */
  class RotomecaTabs extends BaseElement {
    static styles = TABS_CSS;
    static template = `<div class="bar" role="tablist" part="tablist" id="bar"><span class="indicator" part="indicator"></span></div><div class="panels"><slot id="panels"></slot></div>`;
    #index = -1;
    #ro = null;
    get selectedIndex() { return this.#index; }
    set selectedIndex(i) { this.select(i); }
    #panels() { return [...this.querySelectorAll(':scope > rds-tab-panel')]; }
    onConnect() {
      const bar = this.$('#bar');
      this.listen(bar, 'click', (e) => { const b = e.target.closest('button'); if (b) this.select(Number(b.dataset.index), true); });
      this.listen(bar, 'keydown', (e) => {
        const buttons = [...bar.querySelectorAll('button:not(:disabled)')];
        const cur = buttons.indexOf(this.shadowRoot.activeElement);
        let next = null;
        if (e.key === 'ArrowRight') next = buttons[(cur + 1) % buttons.length];
        if (e.key === 'ArrowLeft') next = buttons[(cur - 1 + buttons.length) % buttons.length];
        if (e.key === 'Home') next = buttons[0];
        if (e.key === 'End') next = buttons[buttons.length - 1];
        if (next) { e.preventDefault(); next.focus(); this.select(Number(next.dataset.index), true); }
      });
      this.#ro = new ResizeObserver(() => this.#moveIndicator());
      this.#ro.observe(this);
    }
    onDisconnect() { this.#ro?.disconnect(); }
    slotChanged() { this.requestUpdate('slot'); }
    update() {
      const panels = this.#panels();
      const bar = this.$('#bar');
      bar.querySelectorAll('button').forEach((b) => b.remove());
      const uid = this.id || (this.id = `rds-tabs-${Math.random().toString(36).slice(2, 8)}`);
      panels.forEach((p, i) => {
        const b = document.createElement('button');
        b.type = 'button';
        b.setAttribute('role', 'tab');
        b.dataset.index = String(i);
        b.id = `${uid}-tab-${i}`;
        b.disabled = p.hasAttribute('disabled');
        const icon = p.getAttribute('icon');
        if (icon) { const ic = document.createElement('rds-icon'); ic.setAttribute('name', icon); b.append(ic); }
        b.append(p.getAttribute('label') || `Onglet ${i + 1}`);
        bar.append(b);
        p.id = p.id || `${uid}-panel-${i}`;
        p.setAttribute('role', 'tabpanel');
        p.setAttribute('aria-label', p.getAttribute('label') || '');
        b.setAttribute('aria-controls', p.id);
      });
      let index = this.#index;
      if (index < 0 || index >= panels.length) {
        index = panels.findIndex((p) => p.hasAttribute('selected'));
        if (index < 0) index = Number(this.getAttribute('selected')) || 0;
      }
      this.#index = -1;
      this.select(index, false);
    }
    /** Sélectionne l'onglet `index`. */
    select(index, notify = false) {
      const panels = this.#panels();
      if (!panels.length) return;
      index = Math.max(0, Math.min(panels.length - 1, index));
      const changed = index !== this.#index;
      this.#index = index;
      const buttons = [...this.$('#bar').querySelectorAll('button')];
      buttons.forEach((b, i) => { b.setAttribute('aria-selected', String(i === index)); b.tabIndex = i === index ? 0 : -1; });
      panels.forEach((p, i) => {
        const was = !p.hidden;
        p.hidden = i !== index;
        p.tabIndex = 0;
        if (i === index && !was && changed && notify && !reducedMotion())
          p.animate([{ opacity: 0, transform: 'translateY(4px)' }, { opacity: 1, transform: 'none' }], { duration: 200, easing: 'cubic-bezier(0.05, 0.7, 0.1, 1)' });
      });
      this.#moveIndicator();
      if (changed && notify) this.emit('rds-tabs:change', { index, panel: panels[index] });
    }
    #moveIndicator() {
      const b = this.$('#bar').querySelectorAll('button')[this.#index];
      if (!b) return;
      const ind = this.$('.indicator');
      ind.style.setProperty('--_x', `${b.offsetLeft}px`);
      ind.style.setProperty('--_w', String(b.offsetWidth));
    }
  }
  RotomecaTabs.observedAttributes = ['variant', 'full'];

  /** Panneau d'onglet (enfant de `rds-tabs`). */
  class RotomecaTabPanel extends BaseElement {
    static light = true;
    attributeChangedCallback(name, o, v) {
      if (o !== v && name !== 'hidden') this.closest('rds-tabs')?.requestUpdate('panel');
    }
  }
  RotomecaTabPanel.observedAttributes = ['label', 'icon', 'disabled'];

  // ── Accordéon ─────────────────────────────────────────────────────────────────

  const ACCORDION_ITEM_CSS = `
:host { display: block; box-shadow: inset 0 -1px 0 var(--ds-border-subtle); }
.heading { margin: 0; font: inherit; }
button {
  display: flex; align-items: center; gap: var(--ds-space-3, 0.75rem); width: 100%;
  min-height: 3.5rem; padding: var(--ds-space-3, 0.75rem) var(--ds-space-4, 1rem);
  font: inherit; font-weight: 600; text-align: left;
  color: var(--ds-text-default); background: transparent; border: 0; border-radius: var(--ds-input-radius, 0.625rem); cursor: pointer;
  outline: 3px solid transparent; outline-offset: -3px;
  transition: background-color var(--_d-instant) var(--_ease), color var(--_d-instant) var(--_ease);
}
button:hover { background: var(--ds-background-action-tertiary-hover); }
button:focus-visible { outline-color: var(--ds-focus-ring-color); }
:host([open]) button { color: var(--ds-text-action-tertiary); }
.label { flex: 1; }
#icon { --ds-icon-size: 1.25rem; }
#icon[hidden] { display: none; }
.chevron { --ds-icon-size: 1.25rem; transition: transform var(--_d-medium) var(--_ease); }
:host([open]) .chevron { transform: rotate(180deg); }
.region { padding: 0 var(--ds-space-4, 1rem) var(--ds-space-4, 1rem); line-height: 1.5rem; }
.region[hidden] { display: none; }
:host([disabled]) button { opacity: var(--ds-opacity-disabled, 0.55); cursor: not-allowed; }`;

  /** Élément d'accordéon : en-tête bouton (`aria-expanded`), contenu révélé en fondu. */
  class RotomecaAccordionItem extends BaseElement {
    static styles = ACCORDION_ITEM_CSS;
    static template = `<div class="heading" role="heading" id="heading"><button type="button" id="btn" aria-controls="region" part="button"><rds-icon id="icon" hidden></rds-icon><span class="label"><span id="label-text"></span><slot name="label"></slot></span><rds-icon class="chevron" name="chevron-down"></rds-icon></button></div><div class="region" id="region" role="region" aria-labelledby="btn" part="content"><slot></slot></div>`;
    static shadowOptions = { mode: 'open', delegatesFocus: true };
    get open() { return this.hasAttribute('open'); }
    set open(v) { this.toggleAttribute('open', !!v); }
    onConnect() {
      this.listen(this.$('#btn'), 'click', () => { if (!this.hasAttribute('disabled')) this.toggle(); });
    }
    toggle(force) {
      const next = force === undefined ? !this.open : !!force;
      if (next === this.open) return;
      this.open = next;
      this.emit('rds-accordion:toggle', { open: next });
    }
    update(changed) {
      const open = this.open;
      const btn = this.$('#btn');
      btn.setAttribute('aria-expanded', String(open));
      btn.disabled = this.hasAttribute('disabled');
      const region = this.$('#region');
      const was = !region.hidden;
      region.hidden = !open;
      if (open && !was && changed.has('open') && !reducedMotion())
        region.animate([{ opacity: 0, transform: 'translateY(-6px)' }, { opacity: 1, transform: 'none' }], { duration: 250, easing: 'cubic-bezier(0.05, 0.7, 0.1, 1)' });
      this.$('#label-text').textContent = this.getAttribute('label') || '';
      this.$('#heading').setAttribute('aria-level', this.closest('rds-accordion')?.getAttribute('level') || this.getAttribute('level') || '3');
      const icon = this.getAttribute('icon');
      this.$('#icon').hidden = !icon;
      if (icon) this.$('#icon').setAttribute('name', icon);
    }
  }
  RotomecaAccordionItem.observedAttributes = ['open', 'label', 'icon', 'disabled', 'level'];

  /** Groupe d'accordéons ; `single` n'autorise qu'un élément ouvert à la fois. */
  class RotomecaAccordion extends BaseElement {
    static styles = `:host { display: block; border-radius: var(--ds-radius-lg, 1rem); } :host([variant='contained']) { background: var(--ds-background-surface-variant); padding: var(--ds-space-2, 0.5rem); }`;
    static template = `<slot></slot>`;
    onConnect() {
      this.listen(this, 'rds-accordion:toggle', (e) => {
        if (!this.hasAttribute('single') || !e.detail.open) return;
        for (const item of this.querySelectorAll(':scope > rds-accordion-item[open]')) if (item !== e.target) item.open = false;
      });
    }
  }
  RotomecaAccordion.observedAttributes = ['single', 'level'];

  // ── Toast ─────────────────────────────────────────────────────────────────────

  const TOAST_ICONS = { info: 'info', success: 'circle-check', warning: 'triangle-alert', error: 'circle-alert' };
  const TOAST_CSS = `
:host { display: block; pointer-events: auto; }
.toast {
  display: flex; align-items: center; gap: var(--ds-space-3, 0.75rem);
  min-width: min(20rem, calc(100vw - 2rem)); max-width: min(32rem, calc(100vw - 2rem));
  padding: 0.75rem 0.5rem 0.75rem 1rem;
  color: var(--ds-text-inverse); background: var(--ds-background-inverse);
  border-radius: var(--ds-input-radius, 0.625rem); box-shadow: var(--ds-shadow-3), 0 0 calc(var(--_fx-glow) * 24px) color-mix(in srgb, var(--ds-input-ring-1) calc(var(--_fx-glow) * 25%), transparent);
  animation: rds-toast-in var(--_d-long) var(--_ease-pop);
  position: relative; overflow: hidden;
}
.timer {
  position: absolute; left: 0; right: 0; bottom: 0; height: 3px; transform-origin: left;
  background: linear-gradient(90deg, var(--ds-input-ring-1), var(--ds-input-ring-2), var(--ds-input-ring-3), var(--ds-input-ring-4));
  opacity: var(--_fx-sweep); animation: rds-toast-timer var(--_dur, 5000ms) linear forwards;
}
:host(:state(paused)) .timer { animation-play-state: paused; }
:host(:state(persistent)) .timer { display: none; }
@keyframes rds-toast-timer { to { transform: scaleX(0); } }
:host(:state(leaving)) .toast { animation: rds-toast-out var(--_d-medium) var(--_ease-out) forwards; }
.icon { --ds-icon-size: 1.25rem; flex: none; }
.icon[hidden] { display: none; }
.msg { flex: 1; line-height: 1.25rem; font-size: 0.9375rem; }
.action { font: inherit; font-weight: 700; font-size: 0.875rem; color: var(--ds-text-action-inverse); background: none; border: 0; border-radius: 4px; padding: 0.5rem 0.625rem; cursor: pointer; }
.action:hover { text-decoration: underline; text-underline-offset: 3px; }
.action:focus-visible, .close:focus-visible { outline: 3px solid var(--ds-text-inverse); }
.action[hidden] { display: none; }
.close { display: grid; place-items: center; width: 2rem; height: 2rem; flex: none; border: 0; border-radius: 50%; background: none; color: inherit; cursor: pointer; }
.close:hover { background: color-mix(in srgb, currentColor 12%, transparent); }
.close rds-icon { --ds-icon-size: 1.125rem; }
@keyframes rds-toast-in { from { opacity: 0; transform: translateY(12px) scale(0.98); } }
@keyframes rds-toast-out { to { opacity: 0; transform: translateX(16px); } }`;

  /** Notification éphémère (snackbar). Utiliser `Rotomeca.toast({ message, type, action, duration })`. */
  class RotomecaToast extends BaseElement {
    static styles = TOAST_CSS;
    static template = `<div class="toast" part="toast"><rds-icon class="icon" id="icon" hidden></rds-icon><div class="msg"><slot></slot></div><button class="action" id="action" type="button" hidden></button><button class="close" id="close" type="button" aria-label="Fermer"><rds-icon name="x"></rds-icon></button><span class="timer" aria-hidden="true"></span></div>`;
    #timer = 0;
    #remaining = 0;
    #start = 0;
    onConnect() {
      this.listen(this.$('#close'), 'click', () => this.dismiss());
      this.listen(this.$('#action'), 'click', () => { this.emit('rds-toast:action'); this.dismiss(); });
      this.listen(this, 'pointerenter', () => this.#pause());
      this.listen(this, 'pointerleave', () => this.#resume());
      this.listen(this, 'focusin', () => this.#pause());
      this.listen(this, 'focusout', () => this.#resume());
      this.#remaining = Number(this.getAttribute('duration') ?? 5000);
      this.style.setProperty('--_dur', `${this.#remaining}ms`);
      this.setState('persistent', !(this.#remaining > 0));
      this.#resume();
    }
    onDisconnect() { clearTimeout(this.#timer); }
    update() {
      const type = this.getAttribute('type');
      const icon = this.getAttribute('icon') || TOAST_ICONS[type] || '';
      this.$('#icon').hidden = !icon;
      if (icon) this.$('#icon').setAttribute('name', icon);
      const action = this.getAttribute('action');
      this.$('#action').hidden = !action;
      this.$('#action').textContent = action || '';
      this.internals.role = type === 'error' ? 'alert' : 'status';
    }
    #pause() { clearTimeout(this.#timer); if (this.#start) this.#remaining -= Date.now() - this.#start; this.#start = 0; this.setState('paused', true); }
    #resume() {
      this.setState('paused', false);
      if (!(this.#remaining > 0)) return;
      this.#start = Date.now();
      clearTimeout(this.#timer);
      this.#timer = setTimeout(() => this.dismiss(), this.#remaining);
    }
    dismiss() {
      clearTimeout(this.#timer);
      this.emit('rds-toast:close');
      if (reducedMotion()) return this.remove();
      this.setState('leaving', true);
      setTimeout(() => this.remove(), 220);
    }
  }
  RotomecaToast.observedAttributes = ['type', 'icon', 'action', 'duration'];

  let toaster = null;
  function getToaster() {
    if (toaster && toaster.isConnected) return toaster;
    toaster = document.createElement('div');
    toaster.className = 'rds-toaster';
    toaster.setAttribute('aria-live', 'polite');
    toaster.setAttribute('role', 'region');
    toaster.setAttribute('aria-label', 'Notifications');
    adoptGlobal('toaster', `.rds-toaster { position: fixed; inset: auto var(--ds-space-4, 1rem) var(--ds-space-4, 1rem) auto; margin: 0; padding: 0; border: 0; background: none; overflow: visible; display: flex; flex-direction: column; align-items: flex-end; gap: var(--ds-space-2, 0.5rem); z-index: var(--ds-z-toast, 1100); pointer-events: none; }
@media (max-width: 40rem) { .rds-toaster { inset: auto var(--ds-space-2, 0.5rem) var(--ds-space-2, 0.5rem); align-items: stretch; } }`);
    if (supportsPopover) toaster.setAttribute('popover', 'manual');
    document.body.append(toaster);
    if (supportsPopover) toaster.showPopover();
    return toaster;
  }

  /** Affiche une notification. `options` : texte ou `{ message, type, action, duration, onAction }`. */
  function toast(options) {
    const o = typeof options === 'string' ? { message: options } : options;
    const el = document.createElement('rds-toast');
    if (o.type) el.setAttribute('type', o.type);
    if (o.icon) el.setAttribute('icon', o.icon);
    if (o.action) el.setAttribute('action', o.action);
    el.setAttribute('duration', String(o.duration ?? 5000));
    el.textContent = o.message ?? '';
    if (o.onAction) el.addEventListener('rds-toast:action', o.onAction);
    const host = getToaster();
    // Le conteneur repasse au premier plan (au-dessus d'une modale ouverte).
    if (supportsPopover) { host.hidePopover(); host.showPopover(); }
    host.append(el);
    return el;
  }

  // ── Fieldset ──────────────────────────────────────────────────────────────────

  const FIELDSET_CSS = `
:host { display: block; }
.group { display: grid; gap: var(--ds-space-2, 0.5rem); }
.legend { font-weight: 600; line-height: 1.5rem; color: var(--ds-text-default); display: flex; align-items: center; gap: 0.375rem; }
.req { color: var(--ds-text-danger); }
.req[hidden] { display: none; }
.items { display: flex; flex-direction: column; gap: var(--ds-space-1, 0.25rem); padding-block: var(--ds-space-1, 0.25rem); }
:host([inline]) .items { flex-direction: row; flex-wrap: wrap; column-gap: var(--ds-space-6, 1.5rem); }
:host(:state(error)) .items { padding-left: var(--ds-space-3, 0.75rem); box-shadow: inset 2px 0 0 var(--ds-input-border-error); }
:host(:state(success)) .items { padding-left: var(--ds-space-3, 0.75rem); box-shadow: inset 2px 0 0 var(--ds-input-border-success); }
.messages { display: grid; gap: var(--ds-space-1, 0.25rem); }`;

  /** Groupe de champs : légende, indice, contrôles (cases, radios, switchs…), message de validation commun. */
  class RotomecaFieldset extends BaseElement {
    static styles = FIELDSET_CSS;
    static template = `<div class="group" id="group" part="group" aria-labelledby="legend"><div class="legend" id="legend"><span id="legend-text"></span><slot name="legend"></slot><span class="req" id="req" aria-hidden="true" hidden>*</span><slot name="helper"></slot></div><rds-message id="hint"><slot name="hint" id="hint-slot"></slot></rds-message><div class="items" part="items"><slot></slot></div><div class="messages"><rds-message id="error" state="error" hidden><slot name="error"></slot></rds-message><rds-message id="success" state="success" hidden><slot name="success"></slot></rds-message></div></div>`;
    update() {
      const radio = this.querySelector(':scope > rds-radio, :scope rds-radio');
      const group = this.$('#group');
      group.setAttribute('role', radio ? 'radiogroup' : 'group');
      this.$('#legend-text').textContent = this.getAttribute('legend') || '';
      this.$('#req').hidden = !this.hasAttribute('required');
      const state = this.getAttribute('state');
      this.setState('error', state === 'error');
      this.setState('success', state === 'success');
      this.$('#error').hidden = state !== 'error';
      this.$('#success').hidden = state !== 'success';
      group.setAttribute('aria-describedby', ['hint', state === 'error' ? 'error' : state === 'success' ? 'success' : ''].filter(Boolean).join(' '));
      if (this.hasAttribute('required')) group.setAttribute('aria-required', 'true'); else group.removeAttribute('aria-required');
      const disabled = this.hasAttribute('disabled');
      for (const c of this.querySelectorAll('rds-checkbox, rds-radio, rds-switch, rds-input, rds-select, rds-textarea, rds-segmented-control'))
        if (disabled) { c.setAttribute('disabled', ''); c.dataset.fsDisabled = ''; }
        else if (c.dataset.fsDisabled !== undefined) { c.removeAttribute('disabled'); delete c.dataset.fsDisabled; }
    }
    slotChanged() { this.requestUpdate('slot'); }
  }
  RotomecaFieldset.observedAttributes = ['legend', 'state', 'required', 'disabled', 'inline'];

  // ── Groupe de boutons ─────────────────────────────────────────────────────────

  const BUTTON_GROUP_CSS = `
:host { display: inline-flex; flex-wrap: wrap; gap: var(--ds-space-2, 0.5rem); vertical-align: middle; }
:host([orientation='vertical']) { flex-direction: column; align-items: stretch; }
:host([align='end']) { justify-content: flex-end; }
:host([align='center']) { justify-content: center; }
:host([align='between']) { justify-content: space-between; }
:host([align]) , :host([full]) { display: flex; }
:host([full]) ::slotted(*) { flex: 1; }
:host([attached]) { gap: 0; flex-wrap: nowrap; }
:host([attached]) ::slotted(*) { --_radius: 0; }
:host([attached]:not([orientation='vertical'])) ::slotted(:first-child) { --_radius: var(--ds-button-radius, 5px) 0 0 var(--ds-button-radius, 5px); }
:host([attached]:not([orientation='vertical'])) ::slotted(:last-child) { --_radius: 0 var(--ds-button-radius, 5px) var(--ds-button-radius, 5px) 0; }
:host([attached]:not([orientation='vertical'])) ::slotted(:not(:first-child)) { margin-left: -2px; }
:host([attached][orientation='vertical']) ::slotted(:first-child) { --_radius: var(--ds-button-radius, 5px) var(--ds-button-radius, 5px) 0 0; }
:host([attached][orientation='vertical']) ::slotted(:last-child) { --_radius: 0 0 var(--ds-button-radius, 5px) var(--ds-button-radius, 5px); }
:host([attached][orientation='vertical']) ::slotted(:not(:first-child)) { margin-top: -2px; }
::slotted(:focus-within) { z-index: 1; }`;

  /** Groupe de boutons : espacés (barre d'actions) ou accolés (`attached`), horizontal ou vertical. */
  class RotomecaButtonGroup extends BaseElement {
    static styles = BUTTON_GROUP_CSS;
    static template = `<slot></slot>`;
    update() {
      this.internals.role = 'group';
      this.internals.ariaLabel = this.getAttribute('label') || null;
    }
  }
  RotomecaButtonGroup.observedAttributes = ['label'];

  // ── Menu déroulant ────────────────────────────────────────────────────────────

  const MENU_CSS = `
:host { display: inline-flex; position: relative; vertical-align: middle; }
.menu {
  position: fixed; inset: auto; margin: 0; border: 1px solid var(--ds-border-subtle);
  min-width: 12rem; max-width: min(22rem, calc(100vw - 16px)); max-height: min(24rem, calc(100vh - 16px)); overflow: auto;
  padding: 0.375rem; border-radius: var(--ds-radius-lg, 1rem);
  background: var(--ds-background-overlay); color: var(--ds-text-default); box-shadow: var(--ds-shadow-3);
  opacity: 0; transform: scale(0.96) translateY(-4px);
  transition: opacity var(--_d-medium) var(--_ease-in), transform var(--_d-long) var(--_ease-in), overlay var(--_d-medium) allow-discrete, display var(--_d-medium) allow-discrete;
}
.menu[data-side='top'] { transform-origin: bottom left; }
.menu[data-side='bottom'] { transform-origin: top left; }
.menu:popover-open, .menu[data-open] { opacity: 1; transform: none; box-shadow: var(--ds-shadow-3), 0 0 calc(var(--_fx-glow) * 28px) color-mix(in srgb, var(--ds-input-ring-1) calc(var(--_fx-glow) * 22%), transparent); }
@starting-style { .menu:popover-open { opacity: 0; transform: scale(0.96) translateY(-4px); } }
.menu:not([popover]) { display: none; }
.menu:not([popover])[data-open] { display: block; z-index: var(--ds-z-overlay, 1000); }
::slotted(rds-divider) { margin-block: 0.25rem; }
::slotted([slot='header']) { display: block; padding: 0.5rem 0.75rem 0.25rem; font-size: 0.75rem; font-weight: 600; color: var(--ds-text-muted); }`;

  /** Menu déroulant : déclencheur (slot `trigger`), éléments `rds-menu-item`, navigation clavier complète. */
  class RotomecaMenu extends BaseElement {
    static styles = MENU_CSS;
    static template = `<slot name="trigger" id="trigger"></slot><div class="menu" id="menu" role="menu" part="menu"><slot name="header"></slot><slot id="items"></slot></div>`;
    #trigger() { return this.$('#trigger').assignedElements()[0]; }
    #items() { return [...this.querySelectorAll('rds-menu-item')].filter((i) => !i.hasAttribute('disabled')); }
    build() { if (supportsPopover) this.$('#menu').setAttribute('popover', 'manual'); }
    get open() { return isLayerOpen(this.$('#menu')); }
    onConnect() {
      this.listen(this.$('#trigger'), 'click', () => (this.open ? this.close() : this.show()));
      this.listen(this.$('#trigger'), 'keydown', (e) => {
        if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { e.preventDefault(); this.show(e.key === 'ArrowUp' ? 'last' : 'first'); }
      });
      const menu = this.$('#menu');
      this.listen(menu, 'keydown', (e) => {
        const items = this.#items();
        const i = items.indexOf(document.activeElement);
        const go = (n) => { e.preventDefault(); items[(n + items.length) % items.length]?.focus(); };
        if (e.key === 'ArrowDown') go(i + 1);
        else if (e.key === 'ArrowUp') go(i - 1);
        else if (e.key === 'Home') go(0);
        else if (e.key === 'End') go(items.length - 1);
        else if (e.key === 'Escape') { e.preventDefault(); this.close(true); }
        else if (e.key === 'Tab') this.close(false);
        else if (e.key.length === 1) {
          const k = e.key.toLowerCase();
          const hit = items.find((it, j) => j > i && it.textContent.trim().toLowerCase().startsWith(k)) || items.find((it) => it.textContent.trim().toLowerCase().startsWith(k));
          hit?.focus();
        }
      });
      this.listen(this, 'rds-menu-item:select', (e) => {
        this.emit('rds-menu:select', { value: e.detail.value, item: e.target });
        this.close(true);
      });
      this.listen(document, 'pointerdown', (e) => { if (this.open && !e.composedPath().includes(this)) this.close(false); });
      this.listen(window, 'resize', () => this.open && this.close(false));
    }
    update() {
      const t = this.#trigger();
      if (t) { t.setAttribute('aria-haspopup', 'menu'); t.setAttribute('aria-expanded', String(this.open)); }
    }
    show(focus = 'first') {
      const menu = this.$('#menu');
      showLayer(menu);
      placeFloating(menu, this.#trigger() || this, this.getAttribute('placement') || 'bottom-start', 4);
      this.#trigger()?.setAttribute('aria-expanded', 'true');
      const items = this.#items();
      requestAnimationFrame(() => (focus === 'last' ? items[items.length - 1] : items[0])?.focus());
      this.emit('rds-menu:open');
    }
    close(restoreFocus = false) {
      if (!this.open) return;
      hideLayer(this.$('#menu'));
      this.#trigger()?.setAttribute('aria-expanded', 'false');
      if (restoreFocus) this.#trigger()?.focus();
      this.emit('rds-menu:close');
    }
  }
  RotomecaMenu.observedAttributes = ['placement'];

  const MENU_ITEM_CSS = `
:host { display: block; outline: none; border-radius: var(--ds-radius-xs, 0.25rem); cursor: pointer; }
.item {
  display: flex; align-items: center; gap: 0.75rem; min-height: 2.5rem; padding: 0.5rem 0.75rem;
  border-radius: inherit; color: var(--ds-text-default); text-decoration: none; font: inherit;
  transition: background-color var(--_d-instant) var(--_ease);
}
:host(:hover) .item, :host(:focus-visible) .item { background: var(--ds-background-option-hover); }
:host(:focus-visible) .item { box-shadow: inset 0 0 0 2px var(--ds-focus-ring-color); }
:host(:active) .item { background: var(--ds-background-option-selected); }
:host([danger]) .item { color: var(--ds-text-danger); }
:host([disabled]) { cursor: not-allowed; opacity: var(--ds-opacity-disabled, 0.55); }
:host([checked]) .item { font-weight: 600; }
rds-icon { --ds-icon-size: 1.25rem; flex: none; }
#icon[hidden] { display: none; }
.label { flex: 1; }
.shortcut { font-size: 0.75rem; color: var(--ds-text-muted); font-family: var(--font-mono, monospace); }
#check { visibility: hidden; color: var(--ds-control-checked); }
:host([checked]) #check { visibility: visible; }
:host(:not([checkable])) #check { display: none; }`;

  /** Élément de menu (`role="menuitem"`), avec icône, raccourci, état coché, variante danger, lien `href`. */
  class RotomecaMenuItem extends BaseElement {
    static styles = MENU_ITEM_CSS;
    static template = `<div class="item" part="item"><rds-icon id="icon" hidden></rds-icon><span class="label"><slot></slot></span><span class="shortcut" id="shortcut"></span><rds-icon id="check" name="check"></rds-icon></div>`;
    onConnect() {
      this.listen(this, 'click', () => this.#activate());
      this.listen(this, 'keydown', (e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); this.#activate(); } });
    }
    update() {
      this.internals.role = this.hasAttribute('checkable') ? 'menuitemcheckbox' : 'menuitem';
      if (this.hasAttribute('checkable')) this.internals.ariaChecked = String(this.hasAttribute('checked'));
      this.internals.ariaDisabled = String(this.hasAttribute('disabled'));
      this.tabIndex = -1;
      const icon = this.getAttribute('icon');
      this.$('#icon').hidden = !icon;
      if (icon) this.$('#icon').setAttribute('name', icon);
      this.$('#shortcut').textContent = this.getAttribute('shortcut') || '';
    }
    #activate() {
      if (this.hasAttribute('disabled')) return;
      if (this.hasAttribute('checkable')) this.toggleAttribute('checked');
      this.emit('rds-menu-item:select', { value: this.getAttribute('value') ?? this.textContent.trim() });
      const href = this.getAttribute('href');
      if (href) window.location.assign(href);
    }
  }
  RotomecaMenuItem.observedAttributes = ['icon', 'shortcut', 'checked', 'checkable', 'disabled', 'danger'];

  // ── Indicateur d'étapes ───────────────────────────────────────────────────────

  const STEPPER_CSS = `
:host { display: block; --_n: 1; }
.count { font-size: 0.875rem; line-height: 1.25rem; font-weight: 600; color: var(--ds-text-muted); }
.title { margin: 0.125rem 0 var(--ds-space-3, 0.75rem); font-family: var(--font-display, inherit); font-size: 1.375rem; line-height: 1.75rem; font-weight: 600; color: var(--ds-text-default); }
.bars { display: grid; grid-template-columns: repeat(var(--_n), 1fr); gap: 0.375rem; }
.bar { height: 0.5rem; border-radius: var(--ds-radius-full, 999px); background: var(--ds-background-surface-strong); overflow: hidden; }
.bar::after { content: ''; display: block; height: 100%; border-radius: inherit; background: var(--ds-control-checked); transform: scaleX(0); transform-origin: left; transition: transform var(--_d-long) var(--_ease); }
.bar[data-done]::after { transform: scaleX(1); }
.bar { position: relative; }
/* Étape courante : les couleurs de l'anneau de focus des champs (ring-1 → 4) défilent en boucle. */
.bar[data-current] { box-shadow: 0 0 calc(var(--_fx-glow) * 10px) color-mix(in srgb, var(--ds-input-ring-1) calc(var(--_fx-glow) * 55%), transparent); overflow: hidden; }
.bar[data-current]::after {
  width: 200%; transform: none;
  background: linear-gradient(90deg,
    var(--ds-input-ring-1), var(--ds-input-ring-2), var(--ds-input-ring-3), var(--ds-input-ring-4),
    var(--ds-input-ring-1), var(--ds-input-ring-2), var(--ds-input-ring-3), var(--ds-input-ring-4), var(--ds-input-ring-1));
  animation: rds-step-in var(--_d-long) var(--_ease-in), rds-step-flow 2.4s linear infinite;
}
@keyframes rds-step-flow { from { transform: translateX(-50%); } to { transform: translateX(0); } }
@keyframes rds-step-in { from { opacity: 0; } }
@media (prefers-reduced-motion: reduce) { .bar[data-current]::after { animation: none; transform: translateX(-25%); } }
.next { margin-top: var(--ds-space-2, 0.5rem); font-size: 0.875rem; color: var(--ds-text-muted); }
.next b { color: var(--ds-text-default); font-weight: 600; }
.next:empty { display: none; }`;

  /** Indicateur d'étapes (parcours en plusieurs écrans) : étape courante, titre, étape suivante. */
  class RotomecaStepper extends BaseElement {
    static styles = STEPPER_CSS;
    #typed = null;
    static template = `<div part="stepper"><p class="count" id="count" style="margin:0"></p><p class="title fx-cursor" id="title"></p><div class="bars" id="bars" aria-hidden="true"></div><p class="next" id="next" style="margin-bottom:0"></p></div>`;
    get current() { return Number(this.getAttribute('current')) || 1; }
    set current(v) { this.setAttribute('current', String(v)); }
    update() {
      const steps = (this.getAttribute('steps') || '').split('|').map((s) => s.trim()).filter(Boolean);
      const n = steps.length || Number(this.getAttribute('total')) || 1;
      const cur = Math.max(1, Math.min(n, this.current));
      this.style.setProperty('--_n', String(n));
      this.$('#count').textContent = `Étape ${cur} sur ${n}`;
      const title = steps[cur - 1] || '';
      if (title !== this.#typed) { this.#typed = title; typeText(this.$('#title'), title, this); }
      const bars = this.$('#bars');
      if (bars.childElementCount !== n) bars.replaceChildren(...Array.from({ length: n }, () => Object.assign(document.createElement('span'), { className: 'bar' })));
      [...bars.children].forEach((b, i) => { b.toggleAttribute('data-done', i < cur - 1); b.toggleAttribute('data-current', i === cur - 1); });
      const next = this.$('#next');
      next.replaceChildren();
      if (steps[cur]) { next.append('Étape suivante : '); const b = document.createElement('b'); b.textContent = steps[cur]; next.append(b); }
      this.internals.role = 'group';
      this.internals.ariaLabel = `Étape ${cur} sur ${n}${steps[cur - 1] ? ` : ${steps[cur - 1]}` : ''}`;
    }
  }
  RotomecaStepper.observedAttributes = ['current', 'steps', 'total'];

  // ── Liens d'évitement & retour en haut ───────────────────────────────────────

  const SKIP_CSS = `
:host { position: fixed; top: 0; left: 0; right: 0; z-index: var(--ds-z-toast, 1100); display: flex; justify-content: center; pointer-events: none; }
nav { display: flex; flex-wrap: wrap; gap: var(--ds-space-2, 0.5rem); padding: var(--ds-space-2, 0.5rem); margin-top: var(--ds-space-2, 0.5rem); border-radius: var(--ds-input-radius, 0.625rem); background: var(--ds-background-inverse); box-shadow: var(--ds-shadow-3); transform: translateY(calc(-100% - 1rem)); transition: transform var(--_d-medium) var(--_ease); pointer-events: auto; }
:host(:focus-within) nav { transform: none; }
::slotted(a) { color: var(--ds-text-inverse); font-weight: 600; padding: 0.375rem 0.75rem; border-radius: var(--ds-radius-xs, 0.25rem); text-underline-offset: 3px; }
::slotted(a:focus-visible) { outline: 3px solid var(--ds-text-action-inverse); outline-offset: 0; }`;

  /** Liens d'évitement : invisibles jusqu'au premier Tab, pour aller au contenu ou au menu (RGAA 12.7). */
  class RotomecaSkipLinks extends BaseElement {
    static styles = SKIP_CSS;
    static template = `<nav id="nav" part="nav"><slot></slot></nav>`;
    update() { this.$('#nav').setAttribute('aria-label', this.getAttribute('label') || "Accès rapide"); }
  }
  RotomecaSkipLinks.observedAttributes = ['label'];

  const BACK_TOP_CSS = `
:host { display: inline-flex; }
:host([floating]) { position: fixed; right: var(--ds-space-4, 1rem); bottom: var(--ds-space-4, 1rem); z-index: var(--ds-z-sticky, 100); transition: opacity var(--_d-medium) var(--_ease), transform var(--_d-medium) var(--_ease); }
:host([floating]:not(:state(visible))) { opacity: 0; transform: translateY(12px); pointer-events: none; }
a {
  display: inline-flex; align-items: center; gap: 0.375rem; min-height: 2.5rem; padding: 0 0.875rem;
  font-weight: 600; font-size: 0.875rem; color: var(--ds-text-action-tertiary); text-decoration: none;
  border-radius: var(--ds-radius-full, 999px); transition: background-color var(--_d-instant) var(--_ease);
  outline: 3px solid transparent; outline-offset: 2px;
}
a:hover { background: var(--ds-background-action-tertiary-hover); }
a:focus-visible { outline-color: var(--ds-focus-ring-color); }
:host([floating]) a { background: var(--ds-background-surface); box-shadow: var(--ds-shadow-2); }
rds-icon { --ds-icon-size: 1.125rem; transition: transform var(--_d-medium) var(--_ease); }
a:hover rds-icon { transform: translateY(-2px); }`;

  /** Retour en haut de page : lien en fin de page, ou bouton flottant qui apparaît après défilement. */
  class RotomecaBackToTop extends BaseElement {
    static styles = BACK_TOP_CSS;
    static template = `<a href="#top" id="a" part="link"><rds-icon name="arrow-up"></rds-icon><span id="text"></span></a>`;
    static shadowOptions = { mode: 'open', delegatesFocus: true };
    onConnect() {
      this.listen(this.$('#a'), 'click', (e) => {
        e.preventDefault();
        window.scrollTo({ top: 0, behavior: reducedMotion() ? 'auto' : 'smooth' });
        const target = document.querySelector(this.getAttribute('target') || '#top') || document.querySelector('main, h1');
        if (target) { if (!target.hasAttribute('tabindex')) target.setAttribute('tabindex', '-1'); target.focus({ preventScroll: true }); }
      });
      const check = () => this.setState('visible', window.scrollY > (Number(this.getAttribute('threshold')) || 400));
      this.listen(window, 'scroll', check, { passive: true });
      check();
    }
    update() { this.$('#text').textContent = this.getAttribute('label') || 'Haut de page'; }
  }
  RotomecaBackToTop.observedAttributes = ['label', 'floating', 'threshold', 'target'];

  // ════════════════════════════════════════════════════════════════════════════
  //  ORGANISMES
  // ════════════════════════════════════════════════════════════════════════════

  const DIALOG_CSS = `
:host { display: contents; }
dialog {
  --_w: 35rem;
  width: min(var(--_w), calc(100vw - 2rem)); max-height: min(85vh, calc(100dvh - 2rem));
  padding: 0; border: 0; border-radius: var(--ds-radius-xl, 1.75rem);
  color: var(--ds-text-default); background: var(--ds-background-surface); box-shadow: var(--ds-shadow-3);
  overflow: hidden; display: none; flex-direction: column;
  opacity: 0; transform: translateY(12px) scale(0.97);
  transition: opacity var(--_d-long) var(--_ease-in), transform var(--_d-long) var(--_ease-in), overlay var(--_d-long) allow-discrete, display var(--_d-long) allow-discrete;
}
dialog[open] { display: flex; opacity: 1; transform: none; box-shadow: var(--ds-shadow-3), 0 0 calc(var(--_fx-glow) * 40px) color-mix(in srgb, var(--ds-input-ring-1) calc(var(--_fx-glow) * 25%), transparent); }
@starting-style { dialog[open] { opacity: 0; transform: translateY(12px) scale(0.97); } }
dialog::backdrop { background: var(--ds-background-scrim); opacity: 0; transition: opacity var(--_d-long) var(--_ease), overlay var(--_d-long) allow-discrete, display var(--_d-long) allow-discrete; }
dialog[open]::backdrop { opacity: 1; }
@starting-style { dialog[open]::backdrop { opacity: 0; } }
:host([size='sm']) dialog { --_w: 25rem; }
:host([size='lg']) dialog { --_w: 50rem; }
:host([size='full']) dialog { --_w: 100vw; width: calc(100vw - 2rem); height: calc(100dvh - 2rem); max-height: none; }
header { display: flex; align-items: flex-start; gap: var(--ds-space-3, 0.75rem); padding: var(--ds-space-6, 1.5rem) var(--ds-space-4, 1rem) 0 var(--ds-space-6, 1.5rem); }
.hicon { --ds-icon-size: 1.5rem; color: var(--ds-text-action-tertiary); margin-top: 0.25rem; }
.hicon[hidden] { display: none; }
h2 { flex: 1; margin: 0; padding-top: 0.125rem; font-family: var(--font-display, inherit); font-size: 1.5rem; line-height: 2rem; font-weight: 600; }
.body { flex: 1; overflow: auto; padding: var(--ds-space-4, 1rem) var(--ds-space-6, 1.5rem); line-height: 1.5rem; }
footer { display: flex; flex-wrap: wrap; justify-content: flex-end; gap: var(--ds-space-2, 0.5rem); padding: var(--ds-space-2, 0.5rem) var(--ds-space-6, 1.5rem) var(--ds-space-6, 1.5rem); }
:host(:not(:state(has-actions))) footer { display: none; }
:host([persistent]) #close { display: none; }`;

  /**
   * Modale : `<dialog>` natif (piège du focus, Échap, top layer), titre, contenu, actions.
   * Ouverture / fermeture animées, fond voilé `ds-background-scrim`.
   */
  class RotomecaDialog extends BaseElement {
    static styles = DIALOG_CSS;
    static template = `<dialog id="dialog" part="dialog" aria-labelledby="title"><header part="header"><rds-icon class="hicon" id="hicon" hidden></rds-icon><h2 id="title" class="fx-cursor"><span id="title-text"></span><slot name="heading"></slot></h2><rds-icon-button id="close" icon="x" label="Fermer"></rds-icon-button></header><div class="body" part="body"><slot></slot></div><footer part="footer"><slot name="actions" id="actions"></slot></footer></dialog>`;
    get open() { return this.hasAttribute('open'); }
    set open(v) { this.toggleAttribute('open', !!v); }
    get returnValue() { return this.$('#dialog').returnValue; }
    onConnect() {
      const d = this.$('#dialog');
      this.listen(this.$('#close'), 'click', () => this.close('close'));
      this.listen(d, 'cancel', (e) => { e.preventDefault(); if (!this.hasAttribute('persistent')) this.close('cancel'); });
      this.listen(d, 'click', (e) => { if (e.target === d && !this.hasAttribute('persistent')) this.close('backdrop'); });
      this.listen(d, 'close', () => { if (this.open) this.removeAttribute('open'); });
      // Un bouton portant `data-close` (ou `value`) ferme la modale avec cette valeur.
      this.listen(this, 'click', (e) => {
        const btn = e.target.closest?.('[data-close]');
        if (btn && this.contains(btn)) this.close(btn.getAttribute('data-close') || btn.getAttribute('value') || 'close');
      });
    }
    update(changed) {
      const d = this.$('#dialog');
      if (!d.open || changed.has('heading')) this.$('#title-text').textContent = this.getAttribute('heading') || '';
      const icon = this.getAttribute('icon');
      this.$('#hicon').hidden = !icon;
      if (icon) this.$('#hicon').setAttribute('name', icon);
      this.setState('has-actions', hasContent(this.$('#actions')));
      if (this.getAttribute('role') === 'alertdialog') d.setAttribute('role', 'alertdialog'); else d.removeAttribute('role');
      if (changed.has('open') || changed.has('*')) {
        if (this.open && !d.open) {
          d.showModal();
          typeText(this.$('#title-text'), this.getAttribute('heading') || '', this);
          this.emit('rds-dialog:open');
          const auto = this.querySelector('[autofocus]');
          if (auto) auto.focus();
        } else if (!this.open && d.open) {
          d.close();
          this.emit('rds-dialog:close', { returnValue: d.returnValue });
        }
      }
    }
    slotChanged() { this.setState('has-actions', hasContent(this.$('#actions'))); }
    show() { this.open = true; }
    showModal() { this.open = true; }
    close(returnValue = '') {
      this.$('#dialog').returnValue = returnValue;
      this.open = false;
    }
  }
  RotomecaDialog.observedAttributes = ['open', 'heading', 'icon', 'size', 'persistent', 'role'];

  const DRAWER_CSS = DIALOG_CSS + `
dialog {
  --_w: 24rem;
  margin: 0; height: 100dvh; max-height: none; width: min(var(--_w), calc(100vw - 2.5rem));
  border-radius: 0 var(--ds-radius-xl, 1.75rem) var(--ds-radius-xl, 1.75rem) 0;
  inset: 0 auto 0 0; transform: translateX(-100%);
}
dialog[open] { transform: none; }
@starting-style { dialog[open] { transform: translateX(-100%); opacity: 1; } }
:host([placement='end']) dialog { inset: 0 0 0 auto; border-radius: var(--ds-radius-xl, 1.75rem) 0 0 var(--ds-radius-xl, 1.75rem); transform: translateX(100%); }
:host([placement='end']) dialog[open] { transform: none; }
@starting-style { :host([placement='end']) dialog[open] { transform: translateX(100%); } }
:host([size='sm']) dialog { --_w: 18rem; }
:host([size='lg']) dialog { --_w: 36rem; }
footer { border-top: 1px solid var(--ds-border-subtle); padding-top: var(--ds-space-4, 1rem); }`;

  /** Panneau latéral (tiroir) : même API que `rds-dialog`, glisse depuis le bord (`placement="start|end"`). */
  class RotomecaDrawer extends RotomecaDialog {
    static styles = DRAWER_CSS;
  }
  RotomecaDrawer.observedAttributes = [...RotomecaDialog.observedAttributes, 'placement'];

  // ── En-tête ───────────────────────────────────────────────────────────────────

  const HEADER_CSS = `
:host { display: block; container-type: inline-size; }
:host([sticky]) { position: sticky; top: 0; z-index: var(--ds-z-sticky, 100); }
header {
  background: color-mix(in srgb, var(--ds-background-surface) 92%, transparent);
  backdrop-filter: saturate(1.2) blur(8px);
  box-shadow: inset 0 -1px 0 var(--ds-border-subtle);
  transition: box-shadow var(--_d-medium) var(--_ease);
}
:host(:state(scrolled)) header { box-shadow: var(--ds-shadow-2); }
header { position: relative; overflow: hidden; }
header::after {
  content: ''; position: absolute; left: -100%; right: 0; bottom: 0; height: 2px; pointer-events: none;
  background: linear-gradient(90deg, var(--ds-input-ring-1), var(--ds-input-ring-2), var(--ds-input-ring-3), var(--ds-input-ring-4), var(--ds-input-ring-1), var(--ds-input-ring-2), var(--ds-input-ring-3), var(--ds-input-ring-4), var(--ds-input-ring-1));
  opacity: var(--_fx-border);
  animation: rds-header-flow calc(var(--_fx-border) * 6s) linear infinite;
}
@keyframes rds-header-flow { to { transform: translateX(50%); } }
.inner { display: flex; align-items: center; gap: var(--ds-space-4, 1rem); max-width: var(--ds-header-max, 80rem); margin: 0 auto; min-height: 4rem; padding: 0 var(--ds-space-4, 1rem); }
.brand { display: flex; align-items: center; gap: var(--ds-space-3, 0.75rem); flex: none; font-family: var(--font-display, inherit); font-size: 1.25rem; font-weight: 600; }
.nav { flex: 1; display: flex; align-items: center; min-width: 0; }
.actions { display: flex; align-items: center; gap: var(--ds-space-2, 0.5rem); margin-left: auto; }
#burger { display: none; }
@container (max-width: 48rem) {
  .inner { flex-wrap: wrap; }
  #burger { display: inline-flex; order: 3; }
  .actions { order: 2; }
  .nav { order: 4; flex-basis: 100%; display: none; padding-bottom: var(--ds-space-3, 0.75rem); animation: rds-hd-in var(--_d-long) var(--_ease-in); }
  :host(:state(menu-open)) .nav { display: block; }
}
@keyframes rds-hd-in { from { opacity: 0; transform: translateY(-6px); } }`;

  const HEADER_GLOBAL = `
rds-header [slot='nav'] { display: flex; align-items: center; gap: 0.25rem; flex-wrap: wrap; margin: 0; padding: 0; list-style: none; }
rds-header [slot='nav'] a { position: relative; display: inline-flex; align-items: center; min-height: 2.5rem; padding: 0 0.875rem; border-radius: var(--ds-radius-full, 999px); font-weight: 600; color: var(--ds-text-default); text-decoration: none; transition: background-color 100ms; }
rds-header [slot='nav'] a:hover { background: var(--ds-background-action-tertiary-hover); }
rds-header [slot='nav'] a:focus-visible { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 2px; }
rds-header [slot='nav'] a[aria-current='page'] { color: var(--ds-text-action-tertiary); background: var(--ds-background-surface-variant); }
rds-header [slot='brand'] { color: inherit; text-decoration: none; display: inline-flex; align-items: center; gap: 0.5rem; }
@container (max-width: 48rem) { rds-header [slot='nav'] { flex-direction: column; align-items: stretch; } rds-header [slot='nav'] a { border-radius: var(--ds-input-radius, 0.625rem); } }`;

  /** En-tête de site : marque, navigation, actions ; menu repliable sous 768 px de large ; collant (`sticky`). */
  class RotomecaHeader extends BaseElement {
    static styles = HEADER_CSS;
    static template = `<header part="header"><div class="inner"><div class="brand"><slot name="brand"></slot></div><div class="nav" id="nav"><slot name="nav"></slot></div><div class="actions"><slot name="actions"></slot></div><rds-icon-button id="burger" icon="menu" label="Menu" toggle></rds-icon-button></div></header>`;
    onConnect() {
      adoptGlobal('header', HEADER_GLOBAL);
      this.listen(this.$('#burger'), 'rds-icon-button:toggle', (e) => {
        this.setState('menu-open', e.detail.selected);
        this.$('#burger').setAttribute('icon', e.detail.selected ? 'x' : 'menu');
      });
      const onScroll = () => this.setState('scrolled', this.hasAttribute('sticky') && window.scrollY > 4);
      this.listen(window, 'scroll', onScroll, { passive: true });
      onScroll();
    }
    update() { this.$('#burger').setAttribute('label', this.getAttribute('menu-label') || 'Menu'); this.$('#nav').setAttribute('aria-label', 'Menu principal'); }
  }
  RotomecaHeader.observedAttributes = ['sticky', 'menu-label'];

  // ── Pied de page ──────────────────────────────────────────────────────────────

  const FOOTER_CSS = `
:host { display: block; margin-top: var(--ds-space-12, 3rem); }
footer { background: var(--ds-background-surface-variant); color: var(--ds-text-default); border-top: 1px solid var(--ds-border-subtle); }
.inner { max-width: var(--ds-header-max, 80rem); margin: 0 auto; padding: var(--ds-space-8, 2rem) var(--ds-space-4, 1rem) var(--ds-space-4, 1rem); }
.top { display: grid; grid-template-columns: minmax(12rem, 1fr) 2fr; gap: var(--ds-space-8, 2rem); }
.brand { display: grid; gap: var(--ds-space-2, 0.5rem); align-content: start; font-size: 0.9375rem; color: var(--ds-text-muted); }
.cols { display: grid; grid-template-columns: repeat(auto-fit, minmax(10rem, 1fr)); gap: var(--ds-space-6, 1.5rem); }
.bottom { margin-top: var(--ds-space-8, 2rem); padding-top: var(--ds-space-4, 1rem); border-top: 1px solid var(--ds-border-subtle); display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: var(--ds-space-3, 0.75rem); font-size: 0.8125rem; color: var(--ds-text-muted); }
@media (max-width: 48rem) { .top { grid-template-columns: 1fr; } }`;

  const FOOTER_GLOBAL = `
rds-footer h2, rds-footer h3, rds-footer .rds-footer-title { margin: 0 0 0.5rem; font-size: 0.875rem; font-weight: 700; color: var(--ds-text-default); }
rds-footer ul { margin: 0; padding: 0; list-style: none; display: grid; gap: 0.375rem; }
rds-footer a { color: var(--ds-text-muted); text-decoration: underline; text-decoration-color: transparent; text-underline-offset: 3px; transition: color 100ms, text-decoration-color 150ms; border-radius: 2px; }
rds-footer a:hover { color: var(--ds-text-default); text-decoration-color: currentColor; }
rds-footer a:focus-visible { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 2px; }
rds-footer [slot='bottom'] { display: flex; flex-wrap: wrap; gap: 0.25rem 1rem; }`;

  /** Pied de page : marque et description, colonnes de liens, ligne légale. */
  class RotomecaFooter extends BaseElement {
    static styles = FOOTER_CSS;
    static template = `<footer part="footer"><div class="inner"><div class="top"><div class="brand"><slot name="brand"></slot></div><div class="cols"><slot></slot></div></div><div class="bottom"><slot name="bottom"></slot><slot name="legal"></slot></div></div></footer>`;
    onConnect() { adoptGlobal('footer', FOOTER_GLOBAL); this.internals.role = 'contentinfo'; }
  }

  // ── Navigation latérale (light DOM) ──────────────────────────────────────────

  const SIDENAV_CSS = `
rds-sidenav { display: block; font-size: 0.9375rem; }
rds-sidenav > .rds-sn-title { margin: 0 0 0.5rem; padding: 0 0.75rem; font-size: 0.75rem; font-weight: 700; letter-spacing: 0.04em; text-transform: uppercase; color: var(--ds-text-muted); }
rds-sidenav a, rds-sidenav summary {
  display: flex; align-items: center; gap: 0.75rem; min-height: 2.5rem; padding: 0.375rem 0.75rem;
  border-radius: var(--ds-radius-full, 999px); color: var(--ds-text-default); text-decoration: none; cursor: pointer;
  transition: background-color 100ms, color 100ms;
}
rds-sidenav a:hover, rds-sidenav summary:hover { background: var(--ds-background-action-tertiary-hover); }
rds-sidenav a:focus-visible, rds-sidenav summary:focus-visible { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 0; }
rds-sidenav a[aria-current='page'] { font-weight: 700; color: var(--ds-text-action-tertiary); background: var(--ds-background-surface-strong); }
rds-sidenav details { margin: 0; }
rds-sidenav summary { list-style: none; font-weight: 600; }
rds-sidenav summary::-webkit-details-marker { display: none; }
rds-sidenav summary::after { content: ''; margin-left: auto; width: 0.5rem; height: 0.5rem; border-right: 2px solid currentColor; border-bottom: 2px solid currentColor; transform: rotate(45deg) translateY(-2px); transition: transform 200ms cubic-bezier(0.2, 0, 0, 1); }
rds-sidenav details[open] > summary::after { transform: rotate(-135deg) translateY(-2px); }
rds-sidenav details > :not(summary) { margin-left: 1rem; }
rds-sidenav details[open] > :not(summary) { animation: rds-sn-in 250ms cubic-bezier(0.05, 0.7, 0.1, 1); }
rds-sidenav rds-icon { --ds-icon-size: 1.25rem; }
rds-sidenav .rds-sn-list { display: grid; gap: 0.125rem; }
@keyframes rds-sn-in { from { opacity: 0; transform: translateY(-4px); } }
@media (prefers-reduced-motion: reduce) { rds-sidenav details[open] > :not(summary) { animation: none; } }`;

  /** Navigation latérale : liens et groupes repliables (`<details>`), page courante en pilule. */
  class RotomecaSideNav extends BaseElement {
    static light = true;
    onConnect() {
      adoptGlobal('sidenav', SIDENAV_CSS);
      this.internals.role = 'navigation';
      this.internals.ariaLabel = this.getAttribute('label') || 'Menu latéral';
      whenParsed(this, () => this.#build());
    }
    #build() {
      const title = this.getAttribute('heading');
      if (title && !this.querySelector(':scope > .rds-sn-title')) {
        const t = document.createElement('p');
        t.className = 'rds-sn-title';
        t.textContent = title;
        this.prepend(t);
      }
      // Le groupe qui contient la page courante est ouvert.
      this.querySelector('a[aria-current="page"]')?.closest('details')?.setAttribute('open', '');
    }
  }

  // ── Tableau (light DOM) ───────────────────────────────────────────────────────

  const TABLE_CSS = `
rds-table { display: block; max-width: 100%; overflow-x: auto; border-radius: var(--ds-radius-lg, 1rem); box-shadow: inset 0 0 0 1px var(--ds-border-subtle); background: var(--ds-background-surface); }
rds-table:focus-visible { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 2px; }
rds-table table { width: 100%; border-collapse: separate; border-spacing: 0; font-size: 0.9375rem; line-height: 1.375rem; color: var(--ds-text-default); }
rds-table caption { caption-side: top; text-align: left; padding: 1rem 1rem 0.5rem; font-family: var(--font-display, inherit); font-size: 1.125rem; font-weight: 600; }
rds-table th, rds-table td { padding: 0.75rem 1rem; text-align: left; vertical-align: middle; border-bottom: 1px solid var(--ds-border-subtle); }
rds-table thead th { font-size: 0.8125rem; font-weight: 700; color: var(--ds-text-muted); background: var(--ds-background-surface-variant); white-space: nowrap; }
rds-table[sticky] { max-height: var(--rds-table-max, 24rem); }
rds-table[sticky] thead th { position: sticky; top: 0; z-index: 1; }
rds-table tbody tr:last-child > * { border-bottom: 0; }
rds-table tfoot td, rds-table tfoot th { font-weight: 700; border-top: 1px solid var(--ds-border-strong); border-bottom: 0; }
rds-table[striped] tbody tr:nth-child(even) > * { background: color-mix(in srgb, var(--ds-background-surface-variant) 60%, transparent); }
rds-table[hover] tbody tr { transition: background-color 100ms; }
rds-table[hover] tbody tr:hover > * { background: var(--ds-background-option-hover); }
rds-table[bordered] th + th, rds-table[bordered] td + td, rds-table[bordered] th + td, rds-table[bordered] td + th { border-left: 1px solid var(--ds-border-subtle); }
rds-table[compact] th, rds-table[compact] td { padding: 0.375rem 0.75rem; }
rds-table .rds-num, rds-table [data-type='number'] { text-align: right; font-variant-numeric: tabular-nums; }
rds-table tr[aria-selected='true'] > * { background: var(--ds-background-option-selected); }
rds-table .rds-sort { all: unset; display: inline-flex; align-items: center; gap: 0.25rem; cursor: pointer; border-radius: 4px; }
rds-table .rds-sort:hover { color: var(--ds-text-default); }
rds-table .rds-sort:focus-visible { outline: 3px solid var(--ds-focus-ring-color); outline-offset: 2px; }
rds-table .rds-sort rds-icon { --ds-icon-size: 1rem; opacity: 0.5; transition: transform 200ms cubic-bezier(0.2, 0, 0, 1), opacity 100ms; }
rds-table th[aria-sort] .rds-sort rds-icon { opacity: 1; color: var(--ds-text-action-tertiary); }
rds-table th[aria-sort='descending'] .rds-sort rds-icon { transform: rotate(180deg); }`;

  /** Tableau : enveloppe un `<table>` natif (rayé, survol, bordures, compact, en-tête collant, tri accessible). */
  class RotomecaTable extends BaseElement {
    static light = true;
    onConnect() {
      adoptGlobal('table', TABLE_CSS);
      whenParsed(this, () => this.#build());
    }
    #build() {
      const table = this.querySelector('table');
      if (!table) return;
      // Conteneur défilant focalisable (consultation au clavier).
      if (!this.hasAttribute('tabindex')) this.tabIndex = 0;
      const caption = table.querySelector('caption');
      if (caption) { this.internals.role = 'region'; this.internals.ariaLabel = caption.textContent.trim(); }
      const sortAll = this.hasAttribute('sortable');
      table.querySelectorAll('thead th').forEach((th, col) => {
        if (!(sortAll || th.hasAttribute('data-sort')) || th.querySelector('.rds-sort') || th.hasAttribute('data-nosort')) return;
        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'rds-sort';
        btn.append(...th.childNodes);
        const icon = document.createElement('rds-icon');
        icon.setAttribute('name', th.hasAttribute('aria-sort') ? 'arrow-up' : 'arrow-up-down');
        btn.append(icon);
        th.append(btn);
        btn.addEventListener('click', () => this.sort(col, th.getAttribute('aria-sort') === 'ascending' ? 'descending' : 'ascending'));
      });
    }
    /** Trie le corps du tableau selon la colonne `col`. */
    sort(col, direction = 'ascending') {
      const table = this.querySelector('table');
      const ths = [...table.querySelectorAll('thead th')];
      ths.forEach((th, i) => {
        const icon = th.querySelector('.rds-sort rds-icon');
        if (i === col) { th.setAttribute('aria-sort', direction); icon?.setAttribute('name', 'arrow-up'); }
        else { th.removeAttribute('aria-sort'); icon?.setAttribute('name', 'arrow-up-down'); }
      });
      const body = table.tBodies[0];
      if (!body) return;
      const collator = new Intl.Collator('fr', { numeric: true, sensitivity: 'base' });
      const val = (tr) => { const c = tr.cells[col]; return c ? (c.dataset.value ?? c.textContent.trim()) : ''; };
      const rows = [...body.rows].sort((a, b) => collator.compare(val(a), val(b)) * (direction === 'ascending' ? 1 : -1));
      body.append(...rows);
      this.emit('rds-table:sort', { column: col, direction });
    }
  }

  // ── Paramètres d'affichage : ambiance + mode ──────────────────────────────────

  const THEME_KEY = 'rds-theme';
  const AMBIANCE_KEY = 'rds-ambiance';
  /** Ambiances → identifiants de thème (`data-theme`) pour les modes clair et sombre. */
  const AMBIANCES = {
    automne: { light: 'light', dark: 'dark' },
    programmation: { light: 'code', dark: 'code-dark' },
  };
  const darkQuery = window.matchMedia('(prefers-color-scheme: dark)');
  const store = {
    get(k) { try { return localStorage.getItem(k); } catch { return null; } },
    set(k, v) { try { localStorage.setItem(k, v); } catch { /* stockage indisponible */ } },
  };

  /** Ambiance et mode courants : réglage mémorisé, sinon déduits de `data-theme` posé par la page. */
  function currentTheme() {
    const html = document.documentElement;
    const attr = html.getAttribute('data-theme');
    return {
      ambiance: html.dataset.ambiance || store.get(AMBIANCE_KEY) || (attr ? (attr.startsWith('code') ? 'programmation' : 'automne') : 'automne'),
      mode: html.dataset.themeMode || store.get(THEME_KEY) || (attr ? (/dark$/.test(attr) ? 'dark' : 'light') : 'system'),
    };
  }
  function resolveTheme(ambiance, mode) {
    const a = AMBIANCES[ambiance] || AMBIANCES.automne;
    const m = mode === 'system' ? (darkQuery.matches ? 'dark' : 'light') : mode;
    return m === 'dark' ? a.dark : a.light;
  }
  function applyTheme(ambiance, mode) {
    const html = document.documentElement;
    const theme = resolveTheme(ambiance, mode);
    html.setAttribute('data-theme', theme);
    html.dataset.ambiance = ambiance;
    html.dataset.themeMode = mode;
    return theme;
  }
  /**
   * Change l'ambiance et / ou le mode, et les mémorise pour ce navigateur.
   * `setTheme('dark')`, `setTheme('programmation')` ou `setTheme({ ambiance, mode })`.
   * Renvoie l'identifiant appliqué à `data-theme` (`light`, `dark`, `code`, `code-dark`).
   */
  function setTheme(arg) {
    const next = currentTheme();
    if (typeof arg === 'string') { if (AMBIANCES[arg]) next.ambiance = arg; else next.mode = arg; }
    else if (arg) Object.assign(next, arg);
    store.set(AMBIANCE_KEY, next.ambiance);
    store.set(THEME_KEY, next.mode);
    const theme = applyTheme(next.ambiance, next.mode);
    for (const el of document.querySelectorAll('rds-theme-switcher')) el.requestUpdate('theme');
    return theme;
  }
  darkQuery.addEventListener?.('change', () => {
    const { ambiance, mode } = currentTheme();
    if (mode === 'system' && document.documentElement.dataset.themeMode) applyTheme(ambiance, mode);
  });

  const THEME_SWITCHER_CSS = `
:host { display: inline-flex; }
:host([full]) { display: flex; }
.wrap { display: flex; flex-wrap: wrap; align-items: flex-end; gap: var(--ds-space-4, 1rem) var(--ds-space-6, 1.5rem); width: 100%; }
:host([layout='stacked']) .wrap { flex-direction: column; align-items: stretch; }
.group { display: grid; gap: 0.375rem; }
.lbl { font-size: 0.75rem; line-height: 1rem; font-weight: 600; letter-spacing: 0.02em; color: var(--ds-text-muted); padding-inline: 0.25rem; }
:host([hide-labels]) .lbl { display: none; }
:host([hide-ambiance]) #g-amb, :host([hide-mode]) #g-mode { display: none; }
:host([full]) rds-segmented-control, :host([layout='stacked']) rds-segmented-control { width: 100%; }`;

  /**
   * Paramètres d'affichage : deux réglages lisibles et indépendants —
   * **Ambiance** (Automne / Programmation) et **Mode** (Clair / Sombre / Système).
   * Appliqués à `<html data-theme>` et mémorisés dans le navigateur.
   */
  class RotomecaThemeSwitcher extends BaseElement {
    static styles = THEME_SWITCHER_CSS;
    static template = `<div class="wrap" part="wrap" role="group" id="wrap">
<div class="group" id="g-amb"><span class="lbl" aria-hidden="true">Ambiance</span><rds-segmented-control id="amb" part="ambiance"><option value="automne" data-icon="leaf">Automne</option><option value="programmation" data-icon="code">Programmation</option></rds-segmented-control></div>
<div class="group" id="g-mode"><span class="lbl" aria-hidden="true">Mode</span><rds-segmented-control id="mode" part="mode"><option value="light" data-icon="sun">Clair</option><option value="dark" data-icon="moon">Sombre</option><option value="system" data-icon="monitor">Système</option></rds-segmented-control></div>
</div>`;
    onConnect() {
      const stored = store.get(AMBIANCE_KEY) || store.get(THEME_KEY);
      const html = document.documentElement;
      const inferred = currentTheme();
      const attr = html.getAttribute('data-theme');
      const ambiance = html.dataset.ambiance || store.get(AMBIANCE_KEY) || (attr ? inferred.ambiance : this.getAttribute('default-ambiance') || 'automne');
      const mode = html.dataset.themeMode || store.get(THEME_KEY) || (attr && this.hasAttribute('no-apply') ? inferred.mode : this.getAttribute('default') || 'system');
      if (!this.hasAttribute('no-apply') || stored) applyTheme(ambiance, mode);
      this.$('#amb').value = ambiance;
      this.$('#mode').value = mode;
      const onChange = () => {
        const next = { ambiance: this.$('#amb').value, mode: this.$('#mode').value };
        const theme = setTheme(next);
        this.emit('rds-theme:change', { ...next, theme });
      };
      this.listen(this.$('#amb'), 'rds-segmented-control:change', onChange);
      this.listen(this.$('#mode'), 'rds-segmented-control:change', onChange);
    }
    update(changed) {
      if (changed.has('theme')) {
        const { ambiance, mode } = currentTheme();
        this.$('#amb').value = ambiance;
        this.$('#mode').value = mode;
      }
      this.$('#wrap').setAttribute('aria-label', this.getAttribute('label') || "Paramètres d'affichage");
      this.$('#amb').setAttribute('label', 'Ambiance');
      this.$('#mode').setAttribute('label', 'Mode');
      const iconOnly = this.hasAttribute('icon-only');
      this.$('#mode').querySelectorAll('option').forEach((o) => o.toggleAttribute('data-icon-only', iconOnly));
      for (const id of ['#amb', '#mode']) {
        if (this.hasAttribute('size')) this.$(id).setAttribute('size', this.getAttribute('size'));
        this.$(id).toggleAttribute('full', this.hasAttribute('full') || this.getAttribute('layout') === 'stacked');
      }
    }
  }
  RotomecaThemeSwitcher.observedAttributes = ['label', 'icon-only', 'size', 'layout', 'full', 'hide-labels', 'hide-ambiance', 'hide-mode'];

  // ════════════════════════════════════════════════════════════════════════════
  //  Enregistrement
  // ════════════════════════════════════════════════════════════════════════════

  const REGISTRY = [
    ['rds-icon', RotomecaIcon, 'Icon'],
    ['rds-button', RotomecaButton, 'Button'],
    ['rds-primary-button', RotomecaPrimaryButton, 'PrimaryButton'],
    ['rds-secondary-button', RotomecaSecondaryButton, 'SecondaryButton'],
    ['rds-tertiary-button', RotomecaTertiaryButton, 'TertiaryButton'],
    ['rds-danger-button', RotomecaDangerButton, 'DangerButton'],
    ['rds-icon-button', RotomecaIconButton, 'IconButton'],
    ['rds-badge', RotomecaBadge, 'Badge'],
    ['rds-message', RotomecaMessage, 'Message'],
    ['rds-placeholder', RotomecaPlaceholder, 'Placeholder'],
    ['rds-picture', RotomecaPicture, 'Picture'],
    ['rds-date', RotomecaDate, 'Date'],
    ['rds-fragment', RotomecaFragment, 'Fragment'],
    ['rds-flexbox', RotomecaFlexBox, 'Flexbox'],
    ['rds-input', RotomecaInput, 'Input'],
    ['rds-input-text', RotomecaInputText, 'InputText'],
    ['rds-input-number', RotomecaInputNumber, 'InputNumber'],
    ['rds-input-date', RotomecaInputDate, 'InputDate'],
    ['rds-input-time', RotomecaInputTime, 'InputTime'],
    ['rds-input-datetime', RotomecaInputDateTime, 'InputDateTime'],
    ['rds-input-password', RotomecaInputPassword, 'InputPassword'],
    ['rds-input-search', RotomecaInputSearch, 'InputSearch'],
    ['rds-input-email', RotomecaInputEmail, 'InputEmail'],
    ['rds-input-tel', RotomecaInputTel, 'InputTel'],
    ['rds-input-url', RotomecaInputUrl, 'InputUrl'],
    ['rds-input-color', RotomecaInputColor, 'InputColor'],
    ['rds-input-range', RotomecaInputRange, 'InputRange'],
    ['rds-select', RotomecaSelect, 'Select'],
    ['rds-radio', RotomecaRadio, 'Radio'],
    ['rds-switch', RotomecaSwitch, 'Switch'],
    ['rds-tooltip', RotomecaTooltip, 'Tooltip'],
    ['rds-helper', RotomecaHelper, 'Helper'],
    ['rds-checkbox', RotomecaCheckbox, 'Checkbox'],
    ['rds-textarea', RotomecaTextarea, 'Textarea'],
    ['rds-input-file', RotomecaInputFile, 'InputFile'],
    ['rds-link', RotomecaLink, 'Link'],
    ['rds-tag', RotomecaTag, 'Tag'],
    ['rds-spinner', RotomecaSpinner, 'Spinner'],
    ['rds-progress', RotomecaProgress, 'Progress'],
    ['rds-divider', RotomecaDivider, 'Divider'],
    ['rds-avatar', RotomecaAvatar, 'Avatar'],
    ['rds-segmented-control', RotomecaSegmentedControl, 'SegmentedControl'],
    ['rds-alert', RotomecaAlert, 'Alert'],
    ['rds-callout', RotomecaCallout, 'Callout'],
    ['rds-quote', RotomecaQuote, 'Quote'],
    ['rds-card', RotomecaCard, 'Card'],
    ['rds-breadcrumb', RotomecaBreadcrumb, 'Breadcrumb'],
    ['rds-pagination', RotomecaPagination, 'Pagination'],
    ['rds-tabs', RotomecaTabs, 'Tabs'],
    ['rds-tab-panel', RotomecaTabPanel, 'TabPanel'],
    ['rds-accordion', RotomecaAccordion, 'Accordion'],
    ['rds-accordion-item', RotomecaAccordionItem, 'AccordionItem'],
    ['rds-toast', RotomecaToast, 'Toast'],
    ['rds-fieldset', RotomecaFieldset, 'Fieldset'],
    ['rds-button-group', RotomecaButtonGroup, 'ButtonGroup'],
    ['rds-menu', RotomecaMenu, 'Menu'],
    ['rds-menu-item', RotomecaMenuItem, 'MenuItem'],
    ['rds-stepper', RotomecaStepper, 'Stepper'],
    ['rds-skip-links', RotomecaSkipLinks, 'SkipLinks'],
    ['rds-back-to-top', RotomecaBackToTop, 'BackToTop'],
    ['rds-dialog', RotomecaDialog, 'Dialog'],
    ['rds-drawer', RotomecaDrawer, 'Drawer'],
    ['rds-header', RotomecaHeader, 'Header'],
    ['rds-footer', RotomecaFooter, 'Footer'],
    ['rds-sidenav', RotomecaSideNav, 'SideNav'],
    ['rds-table', RotomecaTable, 'Table'],
    ['rds-theme-switcher', RotomecaThemeSwitcher, 'ThemeSwitcher'],
  ];

  adoptGlobal('fragment', 'rds-fragment { display: contents; }');
  for (const [tag, C, name] of REGISTRY) {
    define(tag, C);
    NS[name] = C;
  }
  Object.assign(NS, { version: VERSION, BaseElement, BaseFormElement, registerIcons, DateUtils, toast, setTheme, placeFloating, tags: Object.fromEntries(REGISTRY.map(([t, , n]) => [n, t])) });
})();
