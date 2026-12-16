// Copyright (c) 2026 Bastivan Consulting SAS.

import { api, ApiError, attempt, avatar, button, checkbox, dialog, field, h, icon, language, select, setLanguage, showMenu, t, toast } from './core.js';
import { AdminPage } from './admin.js';
import { CalendarPage } from './calendar.js';
import { ContactsPage } from './contacts.js';
import { MailPage } from './mail.js';

const root = document.getElementById('app');
let user = null;
let settings = null;
let current = null;

const logo = () => h('img', { src: '/img/logo.svg', alt: '', width: 34, height: 34 });

function showLogon(text) {
   current?.hide();
   current = user = settings = null;
   document.title = 'hMail';
   document.querySelectorAll('.compose, dialog, .menu').forEach(element => element.remove());
   document.body.className = 'logon';

   const name = h('input', { name: 'user', autocomplete: 'username', required: true, value: localStorage.getItem('user') ?? '', spellcheck: false, autocapitalize: 'none' });
   const password = h('input', { name: 'password', type: 'password', autocomplete: 'current-password', required: true });
   const error = h('p', { class: 'form-error', role: 'alert' }, text);
   const submit = h('button', { type: 'submit', class: 'button primary wide' }, h('span', null, t('logon.button')));

   const form = h('form', {
      class: 'logon-form', onsubmit: async event => {
         event.preventDefault();
         submit.disabled = true;
         error.textContent = '';
         try {
            user = await api('/logon', { user: name.value, password: password.value });
            localStorage.setItem('user', name.value.trim());
            await showApplication();
         } catch (problem) {
            error.textContent = problem instanceof ApiError ? problem.message : t('error.unknown');
            password.select();
         }
         submit.disabled = false;
      }
   }, h('div', { class: 'brand' }, logo(), h('span', null, 'hMail V2')), h('h1', null, t('logon.title')), error, field(t('logon.user'), name), field(t('logon.password'), password), submit,
      h('div', { class: 'languages' }, ['fr', 'en'].map(value => h('button', { type: 'button', class: 'text-button', 'aria-current': value === language ? 'true' : null, onclick: () => setLanguage(value) }, value === 'fr' ? 'Français' : 'English'))));

   root.replaceChildren(h('main', { class: 'logon-page' }, h('p', { class: 'slogan' }, t('logon.text')), form));
   (name.value ? password : name).focus();
}

async function showApplication() {
   document.body.className = '';

   // Not available if the COM API can't be used, which does not keep anyone from reading mail.
   settings = user.administration && !user.administrator ? await api('/settings').catch(() => null) : null;
   user.name = settings ? `${settings.firstName} ${settings.lastName}`.trim() : '';
   user.level = settings?.adminLevel ?? (user.administrator ? 2 : 0);
   // The server adds its own signature to messages which it sends, so it's only shown here if it doesn't.
   user.signature = '';

   const pages = {
      ...(user.administrator ? {} : { mail: new MailPage(user), calendar: new CalendarPage(user), contacts: new ContactsPage(user) }),
      ...(user.level > 0 ? { admin: new AdminPage(user) } : {})
   };

   const content = h('main', { id: 'content' });
   const rail = h('nav', { class: 'rail', 'aria-label': t('menu') });

   const open = async name => {
      if (!pages[name])
         name = Object.keys(pages)[0];
      current?.hide();
      current = pages[name];
      document.body.className = 'page-' + name;
      history.replaceState(null, '', '#' + name);
      rail.replaceChildren(h('div', { class: 'rail-logo' }, logo()),
         ...Object.keys(pages).map(key => h('button', { type: 'button', 'aria-current': key === name ? 'page' : null, onclick: () => open(key) }, icon(key, 24), h('span', null, t(key)))),
         h('span', { class: 'space' }),
         h('button', { type: 'button', class: 'account', title: user.user, 'aria-label': user.user, onclick: event => showAccountMenu(event.currentTarget) }, avatar(user.name || user.user)));
      content.replaceChildren(current.element);
      await current.show();
   };

   root.replaceChildren(h('a', { class: 'skip', href: '#content' }, t('skip')), rail, content);
   await open(location.hash.slice(1) || Object.keys(pages)[0]);
}

function showAccountMenu(anchor) {
   showMenu(anchor, [{ text: user.user, icon: 'contacts', action: showSettings }, '-', { text: t('settings'), icon: 'settings', action: showSettings },
   { text: t('logoff'), icon: 'logoff', action: async () => { await attempt(() => api('/logoff', {})); showLogon(); } }]);
}

async function showSettings() {
   const languages = select([['fr', 'Français'], ['en', 'English']], language);
   const content = h('div', { class: 'form' }, h('h3', null, t('settings.general')), field(t('settings.language'), languages));
   let save = async () => { };

   if (settings) {
      const firstName = h('input', { value: settings.firstName, maxLength: 60 }), lastName = h('input', { value: settings.lastName, maxLength: 60 });
      const vacation = checkbox(t('settings.vacationOn'), settings.vacationOn), vacationSubject = h('input', { value: settings.vacationSubject, maxLength: 200 }), vacationText = h('textarea', { rows: 4 });
      const forward = checkbox(t('settings.forwardOn'), settings.forwardOn), forwardTo = h('input', { type: 'email', value: settings.forwardAddress }), keep = checkbox(t('settings.forwardKeep'), settings.forwardKeep);
      const signature = checkbox(t('settings.signatureOn'), settings.signatureOn), signatureText = h('div', { class: 'editor small', contenteditable: 'true', role: 'textbox', 'aria-label': t('settings.signature') });
      vacationText.value = settings.vacationMessage;
      // Cleaned by the server when it was saved.
      signatureText.innerHTML = settings.signatureHtml;

      content.append(h('div', { class: 'columns' }, field(t('contact.firstName'), firstName), field(t('contact.lastName'), lastName)), h('p', { class: 'hint' }, t('settings.quota', settings.quotaUsed)),
         h('h3', null, t('settings.vacation')), vacation, field(t('compose.subject'), vacationSubject), field(t('settings.vacationText'), vacationText),
         h('h3', null, t('settings.forward')), forward, field(t('settings.forwardTo'), forwardTo), keep,
         h('h3', null, t('settings.signature')), signature, signatureText,
         h('h3', null, t('settings.password')), button(t('settings.change'), changePassword));

      save = async () => {
         const data = {
            ...settings, firstName: firstName.value.trim(), lastName: lastName.value.trim(), vacationOn: vacation.input.checked, vacationSubject: vacationSubject.value, vacationMessage: vacationText.value,
            forwardOn: forward.input.checked, forwardAddress: forwardTo.value.trim(), forwardKeep: keep.input.checked, signatureOn: signature.input.checked, signatureHtml: signatureText.innerHTML
         };
         await api('/settings', data);
         settings = data;
         user.name = `${data.firstName} ${data.lastName}`.trim();
      };
   }

   const saved = await dialog(t('settings'), content, [{ text: t('cancel'), action: () => null },
   { text: t('save'), kind: 'primary', action: async () => await attempt(async () => { await save(); return 'saved'; }) ?? false }], 'wide');

   if (saved === 'saved') {
      if (languages.value !== language)
         setLanguage(languages.value);
      toast(t('saved'));
   }
}

async function changePassword() {
   const inputs = ['current', 'new', 'repeat'].map(name => [name, h('input', { type: 'password', autocomplete: name === 'current' ? 'current-password' : 'new-password' })]);
   const value = Object.fromEntries(inputs);

   const changed = await dialog(t('settings.change'), h('div', { class: 'form' }, inputs.map(([name, input]) => field(t('settings.' + name), input))), [{ text: t('cancel'), action: () => null }, {
      text: t('save'), kind: 'primary', action: async () => {
         if (value.new.value !== value.repeat.value) {
            toast(t('settings.different'), 'error');
            return false;
         }
         return await attempt(async () => { await api('/password', { current: value.current.value, new: value.new.value }); return 'changed'; }) ?? false;
      }
   }]);

   if (changed === 'changed')
      showLogon(t('settings.changed'));
}

// On phones, the folders cover the page until something else is touched.
addEventListener('click', event => {
   if (document.body.classList.contains('show-side') && !event.target.closest('.side, .only-small, .menu, dialog')) {
      document.body.classList.remove('show-side');
      event.preventDefault();
      event.stopPropagation();
   }
}, true);

addEventListener('loggedoff', () => { if (user) showLogon(t('logon.again')); });

try {
   user = await api('/me');
   await showApplication();
} catch {
   showLogon('');
}
