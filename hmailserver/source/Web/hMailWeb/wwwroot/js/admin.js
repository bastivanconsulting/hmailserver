// Copyright (c) 2026 Bastivan Consulting SAS.

import { api, attempt, button, checkbox, confirmDialog, dialog, field, h, icon, iconButton, select, t, toast } from './core.js';

const number = value => Number(value).toLocaleString();

export class AdminPage {
   section = null;
   domain = null;

   constructor(user) {
      this.user = user;
      this.menu = h('nav', { class: 'folders' });
      this.content = h('section', { class: 'admin-pane' });
      this.element = h('div', { class: 'page admin-page' }, h('aside', { class: 'side' }, this.menu), this.content);
   }

   // The server decides what is allowed. Administrators of a domain only see their own.
   sections = {
      status: { icon: 'admin', show: () => this.showStatus(), server: true },
      queue: { icon: 'queue', show: () => this.showQueue(), server: true },
      domains: { icon: 'domain', show: () => this.showDomains() }
   };

   async show() {
      this.isServer = this.user.administrator || this.user.level === 2;
      await this.open(this.section ?? (this.isServer ? 'status' : 'domains'));
   }

   hide() { }

   async open(name) {
      this.section = name;
      document.body.classList.remove('show-side');
      this.menu.replaceChildren(...Object.entries(this.sections).filter(([, section]) => this.isServer || !section.server).map(([key, section]) =>
         h('button', { type: 'button', class: 'folder' + (key === name ? ' active' : ''), onclick: () => this.open(key) }, icon(section.icon), h('span', { class: 'name' }, t('admin.' + key)))),
         h('p', { class: 'hint' }, t('admin.more')));
      this.content.replaceChildren(h('p', { class: 'empty' }, t('loading')));
      await attempt(() => this.sections[name].show());
   }

   header(title, ...actions) {
      return h('header', { class: 'admin-header' }, iconButton('menu', t('menu'), () => document.body.classList.toggle('show-side'), { class: 'icon-button only-small' }), h('h1', null, title), h('span', { class: 'space' }), actions);
   }

   table(columns, rows) {
      if (rows.length === 0)
         return h('p', { class: 'empty' }, t('admin.empty'));
      return h('div', { class: 'table' }, h('table', null, h('thead', null, h('tr', null, columns.map(column => h('th', { scope: 'col' }, column)))), h('tbody', null, rows)));
   }

   state(active) {
      return h('span', { class: 'badge ' + (active ? 'good' : 'off') }, t(active ? 'admin.active' : 'admin.inactive'));
   }

   async showStatus() {
      const status = await api('/admin/status');
      const tile = (label, value, kind = '') => h('div', { class: 'tile ' + kind }, h('b', null, value), h('span', null, label));

      this.content.replaceChildren(this.header(t('admin.status'), iconButton('refresh', t('message.refresh'), () => this.open('status'))),
         h('div', { class: 'tiles' }, tile(t('admin.state'), t('admin.state.' + status.state), status.state === 'running' ? 'good' : 'bad'), tile(t('admin.queue'), number(status.queue)),
            tile(t('admin.processed'), number(status.processed)), tile(t('admin.sessions'), number(status.smtp + status.pop3 + status.imap)), tile(t('admin.spam'), number(status.spam)), tile(t('admin.viruses'), number(status.viruses))),
         h('div', { class: 'card' }, [[t('admin.version'), status.version], [t('admin.started'), status.started], ['SMTP', status.smtp], ['IMAP', status.imap], ['POP3', status.pop3]].map(([label, value]) =>
            h('div', { class: 'detail' }, h('span', null, label), h('p', null, String(value))))));
   }

   async showQueue() {
      const queue = await api('/admin/queue');
      const change = (id, remove) => attempt(async () => { await api('/admin/queue', { id: Number(id), remove }); await this.open('queue'); });

      this.content.replaceChildren(this.header(t('admin.queue'), iconButton('refresh', t('message.refresh'), () => this.open('queue'))),
         queue.length === 0 ? h('div', { class: 'empty' }, icon('queue', 48), h('p', null, t('admin.emptyQueue'))) :
            this.table([t('admin.from'), t('admin.to'), t('admin.created'), t('admin.nextTry'), t('admin.tries'), ''], queue.map(item => h('tr', null, h('td', null, item.from), h('td', null, item.to),
               h('td', null, item.created), h('td', null, item.nextTry), h('td', null, item.tries), h('td', { class: 'actions' }, iconButton('sent', t('admin.sendNow'), () => change(item.id, false)),
                  iconButton('trash', t('delete'), async () => { if (await confirmDialog(t('delete'), t('admin.deleteItem', item.to), t('delete'))) change(item.id, true); }))))));
   }

   async showDomains() {
      const domains = await api('/admin/domains');

      this.content.replaceChildren(this.header(t('admin.domains'), this.isServer && button(t('admin.newDomain'), () => this.editDomain(null), 'primary', 'plus')),
         this.table([t('admin.name'), t('admin.accounts'), t('admin.aliases'), t('admin.lists'), '', ''], domains.map(domain => h('tr', null,
            h('td', null, h('button', { type: 'button', class: 'text-button', onclick: () => this.openDomain(domain, 'accounts') }, domain.name)),
            h('td', null, domain.accounts), h('td', null, domain.aliases), h('td', null, domain.lists), h('td', null, this.state(domain.active)),
            h('td', { class: 'actions' }, iconButton('drafts', t('edit'), () => this.editDomain(domain)),
               this.isServer && iconButton('trash', t('delete'), () => this.remove(domain.name, t('admin.deleteDomain', domain.name), `/admin/domains/${domain.id}`, () => this.open('domains'))))))));
   }

   async remove(title, text, path, then) {
      if (await confirmDialog(title, text, t('delete')))
         await attempt(async () => { await api(path, undefined, 'DELETE'); toast(t('deleted')); await then(); });
   }

   // Shows a form, and sends the values to the server.
   async form(title, content, path, read, then) {
      const saved = await dialog(title, h('div', { class: 'form' }, content), [{ text: t('cancel'), action: () => null },
      { text: t('save'), kind: 'primary', action: async () => await attempt(async () => { await api(path, read()); return 'saved'; }) ?? false }]);
      if (saved === 'saved') {
         toast(t('saved'));
         await then();
      }
   }

   input(value, properties) {
      return h('input', { value: String(value ?? ''), maxLength: 250, ...properties });
   }

   editDomain(domain) {
      const name = this.input(domain?.name, { disabled: !this.isServer }), postmaster = this.input(domain?.postmaster), maxSize = this.input(domain?.maxSize ?? 0, { type: 'number', min: '0' });
      const active = checkbox(t('admin.active'), domain?.active ?? true);
      return this.form(domain?.name ?? t('admin.newDomain'), [field(t('admin.name'), name), field(t('admin.postmaster'), postmaster), field(t('admin.maxSize'), maxSize), active], '/admin/domains',
         () => ({ id: domain?.id ?? 0, name: name.value, active: active.input.checked, postmaster: postmaster.value.trim(), maxSize: Number(maxSize.value) || 0, accounts: 0, aliases: 0, lists: 0 }), () => this.open('domains'));
   }

   async openDomain(domain, tab) {
      this.domain = domain;
      const path = `/admin/domains/${domain.id}/${tab}`;
      const again = () => this.openDomain(domain, tab);
      const labels = { accounts: 'admin.newAccount', aliases: 'admin.newAlias', lists: 'admin.newList' };

      await attempt(async () => {
         const items = await api(path);
         const edit = { accounts: item => this.editAccount(item, path, again), aliases: item => this.editAlias(item, path, again), lists: item => this.editList(item, path, again) }[tab];

         const actions = (item, name, text) => h('td', { class: 'actions' }, iconButton('drafts', t('edit'), () => edit(item)), iconButton('trash', t('delete'), () => this.remove(name, text, `${path}/${item.id}`, again)));
         const table = {
            accounts: () => this.table([t('admin.address'), t('admin.name'), t('admin.size'), t('admin.level'), '', ''], items.map(item => h('tr', null, h('td', null, h('b', null, item.address)),
               h('td', null, `${item.firstName} ${item.lastName}`.trim()), h('td', null, item.size.toLocaleString(undefined, { maximumFractionDigits: 1 }) + (item.maxSize > 0 ? ` / ${item.maxSize}` : '')),
               h('td', null, t('admin.level.' + item.adminLevel)), h('td', null, this.state(item.active)), actions(item, item.address, t('admin.deleteAccount', item.address))))),
            aliases: () => this.table([t('admin.address'), t('admin.target'), '', ''], items.map(item => h('tr', null, h('td', null, h('b', null, item.name)), h('td', null, item.value), h('td', null, this.state(item.active)),
               actions(item, item.name, t('admin.deleteItem', item.name))))),
            lists: () => this.table([t('admin.address'), t('admin.members'), t('admin.mode'), '', ''], items.map(item => h('tr', null, h('td', null, h('b', null, item.address)), h('td', null, item.members.length),
               h('td', null, t('admin.mode.' + item.mode)), h('td', null, this.state(item.active)), actions(item, item.address, t('admin.deleteItem', item.address)))))
         }[tab];

         this.content.replaceChildren(h('header', { class: 'admin-header' }, iconButton('back', t('back'), () => this.open('domains')), h('h1', null, domain.name), h('span', { class: 'space' }), button(t(labels[tab]), () => edit(null), 'primary', 'plus')),
            h('div', { class: 'tabs', role: 'tablist' }, Object.keys(labels).map(name => h('button', { type: 'button', role: 'tab', 'aria-selected': String(name === tab), onclick: () => this.openDomain(domain, name) }, t('admin.' + name)))),
            table());
      });
   }

   complete(address) {
      const text = address.trim();
      return text.includes('@') ? text : `${text}@${this.domain.name}`;
   }

   editAccount(item, path, then) {
      const address = this.input(item?.address), firstName = this.input(item?.firstName), lastName = this.input(item?.lastName), maxSize = this.input(item?.maxSize ?? 0, { type: 'number', min: '0' });
      const password = this.input('', { type: 'password', autocomplete: 'new-password' }), active = checkbox(t('admin.active'), item?.active ?? true);
      const level = select([0, 1, ...(this.isServer ? [2] : [])].map(value => [value, t('admin.level.' + value)]), item?.adminLevel ?? 0);
      level.disabled = !this.isServer;

      return this.form(item?.address ?? t('admin.newAccount'), [field(t('admin.address'), address), h('div', { class: 'columns' }, field(t('contact.firstName'), firstName), field(t('contact.lastName'), lastName)),
         field(t('admin.password'), password, item && t('admin.passwordKeep')), field(t('admin.maxSize'), maxSize), field(t('admin.level'), level), active], path,
         () => ({ id: item?.id ?? 0, address: this.complete(address.value), active: active.input.checked, firstName: firstName.value.trim(), lastName: lastName.value.trim(), maxSize: Number(maxSize.value) || 0, size: 0, adminLevel: Number(level.value), password: password.value || null }), then);
   }

   editAlias(item, path, then) {
      const name = this.input(item?.name), value = this.input(item?.value), active = checkbox(t('admin.active'), item?.active ?? true);
      return this.form(item?.name ?? t('admin.newAlias'), [field(t('admin.address'), name), field(t('admin.target'), value), active], path,
         () => ({ id: item?.id ?? 0, name: this.complete(name.value), value: this.complete(value.value), active: active.input.checked }), then);
   }

   editList(item, path, then) {
      const address = this.input(item?.address), members = h('textarea', { rows: 8 }), active = checkbox(t('admin.active'), item?.active ?? true), auth = checkbox(t('admin.auth'), item?.requireAuthentication ?? true);
      members.value = item?.members.join('\n') ?? '';
      // The sender of mode 2 is chosen in Administrator.
      const mode = select([0, 1, 3, ...(item?.mode === 2 ? [2] : [])].map(value => [value, t('admin.mode.' + value)]), item?.mode ?? 1);
      return this.form(item?.address ?? t('admin.newList'), [field(t('admin.address'), address), field(t('admin.members'), members, t('admin.membersHelp')), field(t('admin.mode'), mode), auth, active], path,
         () => ({ id: item?.id ?? 0, address: this.complete(address.value), active: active.input.checked, mode: Number(mode.value), requireAuthentication: auth.input.checked, members: members.value.split(/[\s,;]+/).filter(Boolean) }), then);
   }
}
