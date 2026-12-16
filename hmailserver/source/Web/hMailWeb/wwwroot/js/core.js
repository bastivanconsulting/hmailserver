// Copyright (c) 2026 Bastivan Consulting SAS.

import { texts } from './texts.js';

export const language = localStorage.getItem('language') ?? (navigator.language.startsWith('fr') ? 'fr' : 'en');
document.documentElement.lang = language;

export function setLanguage(value) {
   localStorage.setItem('language', value);
   location.reload();
}

export function t(key, ...values) {
   let text = texts[key]?.[language === 'fr' ? 1 : 0] ?? key;
   values.forEach((value, index) => { text = text.replace(`{${index}}`, value); });
   return text;
}

// Creates an element. Text is always added as text, so that it can't contain any markup.
export function h(tag, properties, ...children) {
   const element = document.createElement(tag);

   for (const [name, value] of Object.entries(properties ?? {})) {
      if (value == null || value === false)
         continue;
      if (name.startsWith('on'))
         element.addEventListener(name.slice(2), value);
      else if (name in element && name !== 'list' && name !== 'form' && typeof value !== 'string')
         element[name] = value;
      else if (name === 'class')
         element.className = value;
      else if (name === 'value')
         element.value = value;
      else
         element.setAttribute(name, value === true ? '' : value);
   }

   for (const child of children.flat(Infinity)) {
      if (child != null && child !== false)
         element.append(child);
   }
   return element;
}

const paths = {
   mail: 'M3 6.5h18v11H3zM3.5 7l8.5 6.5L20.5 7',
   calendar: 'M4 6h16v14H4zM4 10.5h16M8 3.5V7M16 3.5V7M8 14h2M14 14h2M8 17h2',
   contacts: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4.5 20.5c.8-4 3.700-6 7.500-6s6.700 2 7.500 6',
   admin: 'M12 3l7.500 3v5.500c0 4.600-3.100 8-7.500 9.500-4.400-1.500-7.500-4.900-7.500-9.500V6zM9 12l2.200 2.200L15.200 10',
   settings: 'M4 7h9M17 7h3M4 17h3M11 17h9M15 9.200a2.200 2.200 0 1 0 0-4.400 2.200 2.200 0 0 0 0 4.400zM9 19.200a2.200 2.200 0 1 0 0-4.400 2.200 2.200 0 0 0 0 4.400z',
   inbox: 'M4 5h16v14H4zM4 13.500h4.500l1.500 2.500h4l1.500-2.500H20',
   drafts: 'M5 19l1-4L16.500 4.500l3 3L9 18zM14.500 6.500l3 3',
   sent: 'M4 4.500l17 7.500-17 7.500 2.500-7.500zM6.500 12H21',
   archive: 'M3.500 5h17v4h-17zM5 9v10h14V9M10 13h4',
   junk: 'M12 3.500L21 19.500H3zM12 9.500v5M12 17v.5',
   trash: 'M5 7h14M9.500 7V4.500h5V7M6.500 7l1 13h9l1-13M10 10.500v6M14 10.500v6',
   folder: 'M3.500 6h6l2 2.500h9V19h-17z',
   search: 'M10.500 17a6.500 6.500 0 1 0 0-13 6.500 6.500 0 0 0 0 13zM15.500 15.500L21 21',
   plus: 'M12 5v14M5 12h14',
   reply: 'M10 6L4 12l6 6M4.500 12H14c3.500 0 6 2 6 6',
   replyAll: 'M8 6l-6 6 6 6M13 6l-6 6 6 6M7.500 12H16c3 0 5.500 2 5.500 6',
   forward: 'M14 6l6 6-6 6M19.500 12H10c-3.500 0-6 2-6 6',
   flag: 'M6 21V4M6 4.500h11l-2.500 4 2.500 4H6',
   attachment: 'M19 11l-7.500 7.500a4.600 4.600 0 0 1-6.500-6.500L13 4a3 3 0 0 1 4.300 4.300l-8 8a1.500 1.500 0 0 1-2.100-2.100l7-7',
   more: 'M6 12h.01M12 12h.01M18 12h.01',
   close: 'M6 6l12 12M18 6L6 18',
   back: 'M15 5l-7 7 7 7',
   next: 'M9 5l7 7-7 7',
   menu: 'M4 7h16M4 12h16M4 17h16',
   refresh: 'M19.500 9A8 8 0 1 0 20 14M20 4v5h-5',
   check: 'M5 12.500l4.500 4.500L19.500 7',
   question: 'M9 9.500a3 3 0 1 1 4.300 2.700c-.9.500-1.300 1-1.300 2M12 17.500v.1',
   move: 'M3.500 6h6l2 2.500h9V19h-17zM9 14h6M12.500 11.500L15 14l-2.500 2.500',
   read: 'M3.500 10L12 4.500l8.500 5.500v9.500h-17zM3.500 10l8.500 6 8.500-6',
   logoff: 'M14 4.500H5v15h9M10 12h10M17 8.500l3.500 3.500-3.500 3.500',
   picture: 'M4 5h16v14H4zM4 16l4.500-4.500 4 4 2.500-2.500 5 5M15.500 9.500h.01',
   bold: 'M8 5h5a3.500 3.500 0 0 1 0 7H8zM8 12h6a3.500 3.500 0 0 1 0 7H8z',
   italic: 'M14.500 5h-4M13.500 19h-4M13 5l-2 14',
   underline: 'M7 4.500V11a5 5 0 0 0 10 0V4.500M6 20h12',
   bullets: 'M9 6.500h11M9 12h11M9 17.500h11M4.500 6.500h.01M4.500 12h.01M4.500 17.500h.01',
   numbers: 'M10 6.500h10M10 12h10M10 17.500h10M4 5l1.500-1v5M4 14h3l-3 4h3',
   link: 'M10 14a4 4 0 0 0 5.700 0l3-3A4 4 0 0 0 13 5.300l-1 1M14 10a4 4 0 0 0-5.700 0l-3 3A4 4 0 0 0 11 18.700l1-1',
   repeat: 'M5 11V9.500A3.500 3.500 0 0 1 8.500 6H19M16 3l3 3-3 3M19 13v1.500a3.500 3.500 0 0 1-3.500 3.500H5M8 21l-3-3 3-3',
   location: 'M12 21s-6.500-6-6.500-11a6.500 6.500 0 0 1 13 0c0 5-6.500 11-6.500 11zM12 12.500a2.500 2.500 0 1 0 0-5 2.500 2.500 0 0 0 0 5z',
   domain: 'M12 20.500a8.500 8.500 0 1 0 0-17 8.500 8.500 0 0 0 0 17zM3.500 12h17M12 3.500c5 5 5 12 0 17M12 3.500c-5 5-5 12 0 17',
   queue: 'M4 6h16M4 12h16M4 18h9M17 15.500v5M19.500 18L17 20.500 14.500 18'
};

export function icon(name, size = 20) {
   const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
   svg.setAttribute('viewBox', '0 0 24 24');
   svg.setAttribute('width', size);
   svg.setAttribute('height', size);
   svg.setAttribute('aria-hidden', 'true');
   svg.classList.add('icon');
   const path = document.createElementNS('http://www.w3.org/2000/svg', 'path');
   path.setAttribute('d', paths[name] ?? '');
   svg.append(path);
   return svg;
}

export function iconButton(name, title, onclick, properties) {
   return h('button', { type: 'button', class: 'icon-button', title, 'aria-label': title, onclick, ...properties }, icon(name));
}

export function button(text, onclick, kind = '', iconName) {
   return h('button', { type: 'button', class: 'button ' + kind, onclick }, iconName && icon(iconName, 18), h('span', null, text));
}

export class ApiError extends Error { }

// Requests in the background don't keep the user signed in.
export async function api(path, body, method, background) {
   const options = { method: method ?? (body === undefined ? 'GET' : 'POST'), headers: { 'X-hMail': '1', ...(background ? { 'X-hMail-Background': '1' } : {}) } };

   if (body instanceof FormData)
      options.body = body;
   else if (body !== undefined) {
      options.headers['Content-Type'] = 'application/json';
      options.body = JSON.stringify(body);
   }

   let response;
   try {
      response = await fetch('/api' + path, options);
   } catch {
      throw new ApiError(t('error.noConnection'));
   }

   if (response.ok) {
      const text = await response.text();
      return text ? JSON.parse(text) : null;
   }

   let code = 'unknown';
   try {
      code = (await response.json()).error ?? code;
   } catch { /* There is no text for this error. */ }

   if (code === 'loggedOff')
      window.dispatchEvent(new Event('loggedoff'));

   throw new ApiError(code.startsWith('server:') ? t('error.server') + ' ' + code.slice(7) : t('error.' + code));
}

// Runs something which was started by the user, and tells what went wrong.
export async function attempt(action) {
   try {
      return await action();
   } catch (error) {
      if (!(error instanceof ApiError))
         console.error(error);
      toast(error instanceof ApiError ? error.message : t('error.unknown'), 'error');
      return undefined;
   }
}

export function toast(text, kind = '') {
   const box = h('div', { class: 'toast ' + kind, role: kind === 'error' ? 'alert' : 'status' }, text);
   document.getElementById('toasts').append(box);
   setTimeout(() => box.remove(), kind === 'error' ? 8000 : 4000);
}

// Shows a dialog. Each button returns a value, or false to keep the dialog open.
export function dialog(title, content, buttons, kind = '') {
   return new Promise(resolve => {
      const element = h('dialog', { class: 'dialog ' + kind, 'aria-label': title });
      const close = value => { element.close(); element.remove(); resolve(value); };

      element.addEventListener('cancel', event => { event.preventDefault(); close(undefined); });
      element.append(
         h('header', null, h('h2', null, title), iconButton('close', t('close'), () => close(undefined))),
         h('div', { class: 'dialog-body' }, content),
         h('footer', null, buttons.map(item => button(item.text, async () => {
            const value = await item.action?.();
            if (value !== false)
               close(value ?? true);
         }, item.kind))));

      document.body.append(element);
      element.showModal();
      element.querySelector('.dialog-body input, .dialog-body textarea')?.focus();
   });
}

export const confirmDialog = (title, text, action) =>
   dialog(title, h('p', null, text), [{ text: t('cancel'), action: () => null }, { text: action, kind: 'danger', action: () => 'yes' }]).then(value => value === 'yes');

export async function promptDialog(title, label, value = '') {
   const input = h('input', { value, maxLength: 100 });
   return dialog(title, field(label, input), [{ text: t('cancel'), action: () => null }, { text: 'OK', kind: 'primary', action: () => input.value.trim() || false }])
      .then(result => result === true ? null : result);
}

export function field(label, control, help) {
   return h('label', { class: 'field' }, h('span', null, label), control, help && h('small', null, help));
}

export function checkbox(label, checked, onchange) {
   const input = h('input', { type: 'checkbox', checked: !!checked, onchange });
   const element = h('label', { class: 'checkbox' }, input, h('span', null, label));
   element.input = input;
   return element;
}

export function select(options, value, onchange) {
   const element = h('select', { onchange }, options.map(([key, text]) => h('option', { value: String(key) }, text)));
   element.value = String(value);
   return element;
}

// A menu below the element which was clicked.
export function showMenu(anchor, items) {
   document.querySelector('.menu')?.remove();
   const menu = h('div', { class: 'menu', role: 'menu' }, items.filter(Boolean).map(item => item === '-' ? h('hr') :
      h('button', { type: 'button', role: 'menuitem', class: item.kind ?? '', onclick: () => { menu.remove(); item.action(); } }, item.icon && icon(item.icon, 18), h('span', null, item.text))));

   document.body.append(menu);
   const place = anchor.getBoundingClientRect();
   menu.style.top = Math.max(8, Math.min(place.bottom + 4, innerHeight - menu.offsetHeight - 8)) + 'px';
   menu.style.left = Math.max(8, Math.min(place.left, innerWidth - menu.offsetWidth - 8)) + 'px';
   menu.querySelector('button')?.focus();

   const close = event => {
      if (event.type === 'keydown' && event.key !== 'Escape')
         return;
      if (event.type === 'pointerdown' && menu.contains(event.target))
         return;
      menu.remove();
      removeEventListener('pointerdown', close, true);
      removeEventListener('keydown', close, true);
   };
   setTimeout(() => {
      addEventListener('pointerdown', close, true);
      addEventListener('keydown', close, true);
   });
}

const locale = language === 'fr' ? 'fr-FR' : navigator.language.startsWith('en') ? navigator.language : 'en-GB';

export const format = (date, options) => new Intl.DateTimeFormat(locale, options).format(date);

export const formatTime = date => format(date, { hour: '2-digit', minute: '2-digit' });

export function formatShort(date) {
   const now = new Date();
   const days = Math.round((startOfDay(now) - startOfDay(date)) / 86400000);
   if (days === 0)
      return formatTime(date);
   if (days > 0 && days < 7)
      return format(date, { weekday: 'short' });
   return format(date, date.getFullYear() === now.getFullYear() ? { day: 'numeric', month: 'short' } : { day: '2-digit', month: '2-digit', year: 'numeric' });
}

export function formatSize(bytes) {
   if (bytes < 1024 * 1024)
      return Math.max(1, Math.round(bytes / 1024)) + (language === 'fr' ? ' Ko' : ' KB');
   return (bytes / 1024 / 1024).toLocaleString(locale, { maximumFractionDigits: 1 }) + (language === 'fr' ? ' Mo' : ' MB');
}

export const startOfDay = date => new Date(date.getFullYear(), date.getMonth(), date.getDate());
export const addDays = (date, days) => new Date(date.getFullYear(), date.getMonth(), date.getDate() + days, date.getHours(), date.getMinutes());

// The local time, as it's written in forms and sent to the server.
export function toLocalText(date) {
   const two = value => String(value).padStart(2, '0');
   return `${date.getFullYear()}-${two(date.getMonth() + 1)}-${two(date.getDate())}T${two(date.getHours())}:${two(date.getMinutes())}:00`;
}

export function avatar(name, size = '') {
   const words = name.replace(/[^\p{L}\p{N} .@_-]/gu, '').split(/[ .@_-]+/).filter(Boolean);
   const initials = ((words[0]?.[0] ?? '?') + (words.length > 1 && !name.includes('@') ? words.at(-1)[0] : '')).toUpperCase();
   let hash = 0;
   for (const character of name.toLowerCase())
      hash = (hash * 31 + character.codePointAt(0)) >>> 0;
   return h('span', { class: `avatar ${size} color-${hash % 6}`, 'aria-hidden': 'true' }, initials);
}

export const displayName = address => address.name || address.email;
export const formatAddress = address => address.name ? `"${address.name.replace(/["\\]/g, '')}" <${address.email}>` : address.email;
