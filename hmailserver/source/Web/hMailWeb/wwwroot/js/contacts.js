// Copyright (c) 2026 Bastivan Consulting SAS.

import { api, attempt, avatar, button, confirmDialog, dialog, field, h, icon, iconButton, t, toast } from './core.js';
import { compose } from './compose.js';

const getName = contact => `${contact.firstName} ${contact.lastName}`.trim() || contact.company || contact.emails[0] || '';

export class ContactsPage {
   contacts = [];
   current = null;

   constructor(user) {
      this.user = user;
      this.list = h('div', { class: 'message-list' });
      this.details = h('section', { class: 'reader' });
      this.search = h('input', { type: 'search', placeholder: t('contact.search'), 'aria-label': t('contact.search'), oninput: () => this.render() });

      this.element = h('div', { class: 'page contacts-page' },
         h('section', { class: 'list-pane' }, button(t('contact.new'), () => this.edit(null), 'primary wide', 'plus'), h('div', { class: 'search' }, icon('search', 18), this.search), this.list),
         this.details);
   }

   async show() {
      this.showDetails(null);
      await this.load();
   }

   hide() { }

   async load() {
      await attempt(async () => {
         this.contacts = await api('/contacts');
         this.render();
         if (this.current)
            this.showDetails(this.contacts.find(contact => contact.id === this.current.id) ?? null);
      });
   }

   render() {
      const text = this.search.value.trim().toLowerCase();
      const found = this.contacts.filter(contact => [getName(contact), contact.company, ...contact.emails].some(value => value.toLowerCase().includes(text)));
      const rows = [];
      let letter = '';

      for (const contact of found) {
         const first = getName(contact).normalize('NFD')[0]?.toUpperCase() ?? '';
         if (first !== letter)
            rows.push(h('h3', { class: 'group' }, letter = first));
         rows.push(h('button', { type: 'button', class: 'message contact' + (contact.id === this.current?.id ? ' active' : ''), onclick: () => this.showDetails(contact) }, avatar(getName(contact)),
            h('div', { class: 'lines' }, h('span', { class: 'from' }, getName(contact)), h('div', { class: 'preview' }, contact.emails[0] ?? contact.company))));
      }

      this.list.replaceChildren(...rows.length > 0 ? rows : [h('div', { class: 'empty' }, icon('contacts', 48), h('p', null, t('contact.none')))]);
   }

   showDetails(contact) {
      this.current = contact;
      document.body.classList.toggle('reading', !!contact);
      this.render();

      if (!contact) {
         this.details.replaceChildren(h('div', { class: 'empty' }, icon('contacts', 64), h('p', null, t('contact.choose'))));
         return;
      }

      const name = getName(contact);
      const row = (label, value, href) => value && h('div', { class: 'detail' }, h('span', null, label), href ? h('a', { href }, value) : h('p', null, value));
      const phone = value => value && 'tel:' + value.replace(/[^\d+]/g, '');

      this.details.replaceChildren(
         h('div', { class: 'reader-tools' }, iconButton('back', t('back'), () => this.showDetails(null), { class: 'icon-button only-medium' }),
            contact.emails.length > 0 && button(t('contact.write'), () => compose(this.user, { to: [{ name, email: contact.emails[0] }] }), 'primary', 'mail'),
            h('span', { class: 'space' }), iconButton('drafts', t('edit'), () => this.edit(contact)), iconButton('trash', t('delete'), () => this.remove(contact))),
         h('div', { class: 'reader-content card' },
            h('header', { class: 'sender' }, avatar(name, 'huge'), h('div', null, h('h1', null, name), h('p', null, [contact.jobTitle, contact.company].filter(Boolean).join(' · ')))),
            contact.emails.map(email => h('div', { class: 'detail' }, h('span', null, t('logon.user')),
               h('button', { type: 'button', class: 'text-button', onclick: () => compose(this.user, { to: [{ name, email }] }) }, email))),
            row(t('contact.mobile'), contact.mobile, phone(contact.mobile)), row(t('contact.workPhone'), contact.workPhone, phone(contact.workPhone)), row(t('contact.homePhone'), contact.homePhone, phone(contact.homePhone)),
            row(t('contact.street'), [contact.street, `${contact.postalCode} ${contact.city}`.trim(), contact.country].filter(Boolean).join('\n')), row(t('contact.note'), contact.note)));
   }

   async edit(contact) {
      const names = ['firstName', 'lastName', 'company', 'jobTitle', 'mobile', 'workPhone', 'homePhone', 'postalCode', 'city', 'country'];
      const inputs = Object.fromEntries(names.map(name => [name, h('input', { value: contact?.[name] ?? '', maxLength: 250 })]));
      const area = (value, rows) => { const element = h('textarea', { rows, maxLength: 5000 }); element.value = value ?? ''; return element; };
      const emails = area(contact?.emails.join('\n'), 2), street = area(contact?.street, 2), note = area(contact?.note, 3);
      const pair = (...fields) => h('div', { class: 'columns' }, fields.map(name => field(t('contact.' + name), inputs[name])));

      const saved = await dialog(t(contact ? 'edit' : 'contact.new'), h('div', { class: 'form' }, pair('firstName', 'lastName'), pair('company', 'jobTitle'),
         field(t('contact.emails'), emails, t('contact.emailsHelp')), pair('mobile', 'workPhone', 'homePhone'), field(t('contact.street'), street), pair('postalCode', 'city', 'country'), field(t('contact.note'), note)), [
         { text: t('cancel'), action: () => null },
         {
            text: t('save'), kind: 'primary', action: async () => await attempt(async () => {
               const data = Object.fromEntries(names.map(name => [name, inputs[name].value.trim()]));
               return await api('/contacts', { ...data, id: contact?.id ?? '', emails: emails.value.split(/[\s,;]+/).filter(Boolean), street: street.value.trim(), note: note.value.trim() });
            }) ?? false
         }], 'wide');

      if (saved?.id) {
         this.current = { id: saved.id };
         await this.load();
      }
   }

   async remove(contact) {
      if (await confirmDialog(getName(contact), t('contact.deleteText'), t('delete')))
         await attempt(async () => { await api('/contacts/delete', contact); toast(t('deleted')); this.showDetails(null); await this.load(); });
   }
}
