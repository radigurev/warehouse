import { createApp } from 'vue';
import { createPinia } from 'pinia';
import { createVuetify } from 'vuetify';
import * as components from 'vuetify/components';
import * as directives from 'vuetify/directives';
import 'vuetify/styles';
import '@mdi/font/css/materialdesignicons.css';

import App from './App.vue';
import router from './router';
import i18n from '@shared/i18n';

const vuetify = createVuetify({
  components,
  directives,
  theme: {
    defaultTheme: 'light',
    themes: {
      light: {
        colors: {
          primary: '#6366F1',
          secondary: '#94A3B8',
          accent: '#A78BFA',
          error: '#EF4444',
          warning: '#FBBF24',
          info: '#60A5FA',
          success: '#34D399',
          surface: '#F8FAFC',
        },
      },
    },
  },
  defaults: {
    VBtn: {
      rounded: 'pill',
    },
    VTextField: {
      variant: 'outlined',
      rounded: 'lg',
    },
    VNumberInput: {
      variant: 'outlined',
      controlVariant: 'hidden',
      minFractionDigits: 0,
      precision: null,
    },
    VSelect: {
      variant: 'outlined',
      rounded: 'lg',
    },
    VAutocomplete: {
      variant: 'outlined',
      rounded: 'lg',
    },
    VTextarea: {
      variant: 'outlined',
      rounded: 'lg',
    },
    VCard: {
      rounded: 'lg',
    },
    VChip: {
      rounded: 'pill',
    },
  },
});

/** Rewrites the separators of a typed or pasted number: one decimal point, no thousands separators (SDD-UI-001 §2.11). */
function toPointDecimal(text: string): string {
  if (text === ',') return '.';
  const match = text.match(/^(.*)([.,])(\d.*)$/s);
  if (!match) return text;
  const [, whole, separator, fraction] = match;
  const point = whole.includes(separator) ? '' : '.';
  return whole.replace(/[.,]/g, '') + point + fraction;
}

function acceptDecimalComma(event: InputEvent): void {
  const input = event.target;
  if (!(input instanceof HTMLInputElement) || !input.closest('.v-number-input')) return;
  const text = event.data ?? event.dataTransfer?.getData('text/plain') ?? '';
  const data = toPointDecimal(text);
  if (data === text) return;
  event.preventDefault();
  event.stopImmediatePropagation();
  const accepted = input.dispatchEvent(
    new InputEvent('beforeinput', { data, inputType: event.inputType, bubbles: true, cancelable: true }),
  );
  if (!accepted) return;
  input.setRangeText(data, input.selectionStart ?? 0, input.selectionEnd ?? 0, 'end');
  input.dispatchEvent(new Event('input', { bubbles: true }));
}

document.addEventListener('beforeinput', acceptDecimalComma, true);

const app = createApp(App);
app.use(createPinia());
app.use(router);
app.use(vuetify);
app.use(i18n);
app.mount('#app');
