// Copyright (c) 2026 Bastivan Consulting SAS.

import { addDays, api, attempt, avatar, button, confirmDialog, displayName, format, formatShort, formatSize, formatTime, h, icon, iconButton, promptDialog, showMenu, t, toast } from './core.js';
import { compose } from './compose.js';

const pageSize = 50;
const refreshInterval = 60_000;
const mainFolders = ['inbox', 'drafts', 'sent', 'archive', 'junk', 'trash'];

export class MailPage {
   folders = [];
   folder = null;
   filter = 'all';
   query = '';
   messages = [];
   total = 0;
   current = null;
   selected = new Set();

   constructor(user) {
      this.user = user;
      this.folderList = h('nav', { class: 'folders', 'aria-label': t('folder.own') });
      this.list = h('div', { class: 'message-list', role: 'list' });
      this.toolbar = h('div', { class: 'list-tools' });
      this.reader = h('section', { class: 'reader', 'aria-live': 'polite' });
      this.search = h('input', { type: 'search', placeholder: t('message.search'), 'aria-label': t('message.search'), maxLength: 200 });
      this.search.addEventListener('keydown', event => { if (event.key === 'Enter') this.setQuery(this.search.value.trim()); });
      this.search.addEventListener('search', () => this.setQuery(this.search.value.trim()));

      this.element = h('div', { class: 'page mail-page' },
         h('aside', { class: 'side' }, button(t('message.new'), () => compose(this.user, {}, () => this.refresh()), 'primary wide', 'plus'), this.folderList),
         h('section', { class: 'list-pane' }, h('div', { class: 'search' }, icon('search', 18), this.search), this.toolbar, this.list),
         this.reader);
   }

   async show() {
      this.timer ??= setInterval(() => { if (!document.hidden && this.element.isConnected) this.refresh(true); }, refreshInterval);
      this.showReader(null);
      await attempt(async () => {
         await this.loadFolders();
         if (!this.folder)
            this.folder = this.folders[0];
         this.renderFolders();
         await this.load();
      });
   }

   hide() {
      clearInterval(this.timer);
      this.timer = undefined;
   }

   async loadFolders(background) {
      this.folders = await api('/folders', undefined, undefined, background);
      if (this.folder) {
         const { path } = this.folder;
         this.folder = this.folders.find(folder => folder.path === path) ?? this.folders[0];
         // The folder was deleted. Its message must not be used in another one.
         if (this.folder.path !== path) {
            this.reading = null;
            this.showReader(null);
         }
      }
      document.title = (this.folders[0]?.unread ? `(${this.folders[0].unread}) ` : '') + 'hMail';
   }

   async refresh(quiet) {
      const load = async () => {
         await this.loadFolders(quiet);
         this.renderFolders();
         await this.load(true, false, quiet);
      };
      // An error in the background would be repeated every minute.
      if (quiet)
         await load().catch(() => { });
      else
         await attempt(load);
   }

   renderFolders() {
      const row = folder => h('button', {
         type: 'button', class: 'folder' + (folder === this.folder ? ' active' : ''), 'aria-current': folder === this.folder ? 'true' : null,
         title: this.getName(folder), onclick: () => this.open(folder),
         oncontextmenu: event => { event.preventDefault(); this.showFolderMenu(event.currentTarget, folder); }
      }, icon(folder.role || 'folder'), h('span', { class: 'name' }, this.getName(folder)), folder.unread > 0 && h('span', { class: 'count' }, folder.unread));

      const main = mainFolders.map(role => this.folders.find(folder => folder.role === role)).filter(Boolean);
      const own = this.folders.filter(folder => !main.includes(folder)).sort((a, b) => a.path.localeCompare(b.path));

      this.folderList.replaceChildren(...main.map(row),
         h('div', { class: 'folder-title' }, h('h2', null, t('folder.own')), iconButton('plus', t('folder.new'), () => this.createFolder())),
         ...own.map(folder => {
            const element = h('div', { class: 'folder-row' }, row(folder), iconButton('more', t('menu'), event => this.showFolderMenu(event.currentTarget, folder)));
            element.style.paddingLeft = Math.min(folder.depth, 6) * 14 + 'px';
            return element;
         }));
   }

   getName(folder) {
      return folder.role ? t('folder.' + folder.role) : folder.name;
   }

   showFolderMenu(anchor, folder) {
      const own = !folder.role;
      const items = [
         own && { text: t('folder.rename'), icon: 'drafts', action: () => this.renameFolder(folder) },
         own && { text: t('folder.new'), icon: 'plus', action: () => this.createFolder(folder) },
         own && { text: t('delete'), icon: 'trash', kind: 'danger', action: () => this.deleteFolder(folder) },
         (folder.role === 'trash' || folder.role === 'junk') && { text: t('folder.empty'), icon: 'trash', kind: 'danger', action: () => this.emptyFolder(folder) }
      ].filter(Boolean);
      if (items.length > 0)
         showMenu(anchor, items);
   }

   async createFolder(parent) {
      const name = await promptDialog(t('folder.new'), t('folder.name'));
      if (name)
         await attempt(async () => { await api('/folders', { parent: parent?.path ?? null, name }); await this.refresh(); });
   }

   async renameFolder(folder) {
      const name = await promptDialog(t('folder.rename'), t('folder.name'), folder.name);
      if (name && name !== folder.name)
         await attempt(async () => { await api('/folders/rename', { path: folder.path, name }); await this.refresh(); });
   }

   async deleteFolder(folder) {
      if (await confirmDialog(folder.name, t('folder.deleteText'), t('delete')))
         await attempt(async () => { await api('/folders/delete', { path: folder.path }); await this.refresh(); });
   }

   async emptyFolder(folder) {
      if (await confirmDialog(this.getName(folder), t('folder.emptyText'), t('folder.empty')))
         await attempt(async () => { await api('/folders/empty', { path: folder.path }); this.showReader(null); await this.refresh(); });
   }

   async open(folder) {
      this.folder = folder;
      // A message which is still being loaded belongs to the other folder.
      this.reading = null;
      this.filter = 'all';
      this.query = this.search.value = '';
      this.selected.clear();
      this.messages = [];
      document.body.classList.remove('show-side');
      this.renderFolders();
      this.showReader(null);
      this.list.replaceChildren(h('p', { class: 'empty' }, t('loading')));
      await attempt(() => this.load());
   }

   async setQuery(query) {
      if (query === this.query)
         return;
      this.query = query;
      await attempt(() => this.load());
   }

   // Reads the messages from the beginning, or those after the ones which are shown.
   async load(keep, more, background) {
      const request = this.request = {};
      const skip = more ? this.messages.length : 0;
      const take = keep ? Math.min(100, Math.max(pageSize, this.messages.length)) : pageSize;
      const parameters = new URLSearchParams({ folder: this.folder.path, skip, take });
      if (this.filter !== 'all')
         parameters.set('filter', this.filter);
      if (this.query)
         parameters.set('q', this.query);

      const page = await api('/messages?' + parameters, undefined, undefined, background);
      // The user may have chosen another folder in the meantime.
      if (request !== this.request)
         return;

      this.messages = more ? [...this.messages, ...page.messages.filter(message => !this.messages.some(other => other.uid === message.uid))] : page.messages;
      this.total = page.total;
      this.selected = new Set([...this.selected].filter(uid => this.messages.some(message => message.uid === uid)));
      this.renderList();
   }

   renderList() {
      this.renderTools();

      if (this.messages.length === 0) {
         this.list.replaceChildren(h('div', { class: 'empty' }, icon('mail', 48), h('p', null, t('message.none'))));
         return;
      }

      const rows = [];
      let group = '';
      for (const message of this.messages) {
         const title = this.getGroup(new Date(message.date));
         if (title !== group)
            rows.push(h('h3', { class: 'group' }, group = title));
         rows.push(this.createRow(message));
      }

      if (this.messages.length < this.total)
         rows.push(h('div', { class: 'more' }, button(t('message.more'), () => attempt(() => this.load(false, true)))));

      const position = this.list.scrollTop;
      this.list.replaceChildren(...rows);
      this.list.scrollTop = position;
   }

   getGroup(date) {
      const today = new Date();
      if (date >= new Date(today.getFullYear(), today.getMonth(), today.getDate()))
         return t('event.today');
      if (date >= addDays(new Date(today.getFullYear(), today.getMonth(), today.getDate()), -6))
         return format(date, { weekday: 'long' });
      return format(date, { month: 'long', year: 'numeric' });
   }

   createRow(message) {
      const outgoing = this.folder.role === 'sent' || this.folder.role === 'drafts';
      const who = outgoing ? message.to.map(displayName).join(', ') || '—' : displayName(message.from);
      const isSelected = this.selected.has(message.uid);

      const row = h('article', {
         role: 'listitem', tabIndex: 0,
         class: ['message', !message.read && 'unread', isSelected && 'selected', this.current?.uid === message.uid && 'active'].filter(Boolean).join(' '),
         onclick: () => this.openMessage(message),
         onkeydown: event => {
            if (event.target !== event.currentTarget)
               return;
            if (event.key === 'Enter')
               this.openMessage(message);
            if (event.key === 'Delete')
               this.move([message.uid], '@trash');
            if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
               event.preventDefault();
               const all = [...this.list.querySelectorAll('.message')];
               all[all.indexOf(row) + (event.key === 'ArrowDown' ? 1 : -1)]?.focus();
            }
         }
      },
         h('button', {
            type: 'button', class: 'select', role: 'checkbox', 'aria-checked': String(isSelected), 'aria-label': t('message.select'),
            onclick: event => { event.stopPropagation(); this.toggle(message.uid); }
         }, avatar(who), h('span', { class: 'tick' }, icon('check', 18))),
         h('div', { class: 'lines' },
            h('div', { class: 'line' }, h('span', { class: 'from' }, who), h('time', { title: format(new Date(message.date), { dateStyle: 'full', timeStyle: 'short' }) }, formatShort(new Date(message.date)))),
            h('div', { class: 'line' }, h('span', { class: 'subject' }, message.subject || t('message.noSubject')),
               h('span', { class: 'marks' }, message.answered && icon('reply', 15), message.invitation && icon('calendar', 15), message.hasAttachments && icon('attachment', 15),
                  h('button', {
                     type: 'button', class: 'flag' + (message.flagged ? ' on' : ''), title: t(message.flagged ? 'message.unflag' : 'message.flag'), 'aria-pressed': String(message.flagged),
                     onclick: event => { event.stopPropagation(); this.setFlag([message.uid], 'flagged', !message.flagged); }
                  }, icon('flag', 15)))),
            h('div', { class: 'preview' }, message.preview)));
      return row;
   }

   renderTools() {
      if (this.selected.size > 0) {
         const uids = [...this.selected];
         this.toolbar.replaceChildren(
            iconButton('close', t('cancel'), () => { this.selected.clear(); this.renderList(); }),
            h('span', { class: 'selection' }, t('message.selected', uids.length)), h('span', { class: 'space' }),
            iconButton('read', t('message.markRead'), () => this.setFlag(uids, 'read', true)),
            iconButton('archive', t('message.archive'), () => this.move(uids, '@archive')),
            iconButton('move', t('message.move'), event => this.chooseFolder(event.currentTarget, uids)),
            iconButton('trash', t('delete'), () => this.move(uids, '@trash')));
         return;
      }

      this.toolbar.replaceChildren(
         iconButton('menu', t('menu'), () => document.body.classList.toggle('show-side'), { class: 'icon-button only-small' }),
         h('div', { class: 'tabs', role: 'tablist' }, ['all', 'unread', 'flagged'].map(filter => h('button', {
            type: 'button', role: 'tab', 'aria-selected': String(filter === this.filter), onclick: () => { this.filter = filter; attempt(() => this.load()); }
         }, t('message.' + filter)))),
         h('span', { class: 'space' }), iconButton('refresh', t('message.refresh'), () => this.refresh()));
   }

   toggle(uid) {
      if (!this.selected.delete(uid))
         this.selected.add(uid);
      this.renderList();
   }

   chooseFolder(anchor, uids) {
      showMenu(anchor, this.folders.filter(folder => folder !== this.folder && folder.role !== 'drafts').map(folder => ({
         text: this.getName(folder), icon: folder.role || 'folder', action: () => this.move(uids, folder.path)
      })));
   }

   async setFlag(uids, flag, set) {
      await attempt(async () => {
         await api('/messages/flag', { folder: this.folder.path, uids, flag, set });
         for (const message of this.messages.filter(item => uids.includes(item.uid)))
            message[flag] = set;
         this.selected.clear();
         await this.loadFolders();
         this.renderFolders();
         this.renderList();
      });
   }

   async move(uids, target) {
      if (target === '@trash' && this.folder.role === 'trash' && !await confirmDialog(t('delete'), t('message.deleteText'), t('delete')))
         return;

      await attempt(async () => {
         const index = this.messages.findIndex(message => message.uid === this.current?.uid);
         await api('/messages/move', { folder: this.folder.path, uids, target });
         this.messages = this.messages.filter(message => !uids.includes(message.uid));
         this.selected.clear();

         if (this.current && uids.includes(this.current.uid)) {
            const next = this.messages[Math.min(index, this.messages.length - 1)];
            if (next && innerWidth > 1000)
               this.openMessage(next);
            else
               this.showReader(null);
         }
         await this.refresh();
      });
   }

   async openMessage(message) {
      await attempt(async () => {
         const request = this.reading = {};
         const details = await api('/message?' + new URLSearchParams({ folder: this.folder.path, uid: message.uid }));
         if (request !== this.reading)
            return;

         const wasUnread = !message.read;
         message.read = true;

         if (this.folder.role === 'drafts') {
            this.editDraft(details);
            return;
         }

         this.showReader(details);
         this.renderList();

         if (wasUnread) {
            this.folder.unread = Math.max(0, this.folder.unread - 1);
            this.renderFolders();
         }
      });
   }

   showReader(message) {
      this.current = message;
      document.body.classList.toggle('reading', !!message);

      if (!message) {
         this.reader.replaceChildren(h('div', { class: 'empty' }, icon('mail', 64), h('p', null, t('message.choose'))));
         return;
      }

      const uids = [message.uid];
      const answer = mode => this.answer(message, mode);
      const date = new Date(message.date);
      const recipients = (label, list) => list.length > 0 && h('div', { class: 'recipients' }, h('b', null, label + ' '), list.map(displayName).join(', '));

      const frame = h('iframe', {
         class: 'body', title: message.subject || t('message.noSubject'), sandbox: 'allow-same-origin allow-popups allow-popups-to-escape-sandbox',
         src: '/api/message/html?' + new URLSearchParams({ folder: this.folder.path, uid: message.uid })
      });
      frame.addEventListener('load', () => this.fitFrame(frame));

      const images = message.hasRemoteImages && h('div', { class: 'notice' }, icon('picture'), h('span', null, t('message.images')),
         button(t('message.showImages'), () => { images.remove(); frame.src += '&images=true'; }));

      this.reader.replaceChildren(
         h('div', { class: 'reader-tools' },
            iconButton('back', t('back'), () => this.showReader(null), { class: 'icon-button only-medium' }),
            button(t('message.reply'), () => answer('reply'), 'primary', 'reply'),
            iconButton('replyAll', t('message.replyAll'), () => answer('replyAll')),
            iconButton('forward', t('message.forward'), () => answer('forward')),
            h('span', { class: 'space' }),
            iconButton('archive', t('message.archive'), () => this.move(uids, '@archive')),
            iconButton('trash', t('delete'), () => this.move(uids, '@trash')),
            iconButton('more', t('menu'), event => showMenu(event.currentTarget, [
               { text: t(message.flagged ? 'message.unflag' : 'message.flag'), icon: 'flag', action: () => { message.flagged = !message.flagged; this.setFlag(uids, 'flagged', message.flagged); } },
               { text: t('message.markUnread'), icon: 'mail', action: () => { this.showReader(null); this.setFlag(uids, 'read', false); } },
               { text: t('message.move'), icon: 'move', action: () => this.chooseFolder(this.reader.querySelector('.reader-tools button:last-child'), uids) },
               '-',
               this.folder.role === 'junk' ? { text: t('message.notJunk'), icon: 'inbox', action: () => this.move(uids, '@inbox') }
                  : { text: t('message.junk'), icon: 'junk', action: () => this.move(uids, '@junk') },
               { text: t('contact.add'), icon: 'contacts', action: () => this.addContact(message.from) }
            ]))),
         h('div', { class: 'reader-content' },
            h('h1', null, message.subject || t('message.noSubject')),
            h('header', { class: 'sender' }, avatar(displayName(message.from), 'large'),
               h('div', null,
                  h('div', { class: 'line' }, h('strong', null, displayName(message.from)), message.from.name && h('span', { class: 'address' }, message.from.email)),
                  recipients(t('message.to'), message.to), recipients(t('message.cc'), message.cc)),
               h('time', null, format(date, { weekday: 'short', day: 'numeric', month: 'short', year: 'numeric' }) + ' ' + formatTime(date))),
            message.invitation && this.createInvitation(message),
            images,
            message.attachments.length > 0 && h('div', { class: 'attachments' }, message.attachments.map(item => h('a', {
               class: 'attachment', download: item.name, href: '/api/attachment?' + new URLSearchParams({ folder: this.folder.path, uid: message.uid, part: item.part })
            }, icon('attachment'), h('span', null, h('b', null, item.name), h('small', null, formatSize(item.size)))))),
            frame));
   }

   // The message is as high as its content, so that only the page scrolls.
   fitFrame(frame) {
      const fit = () => {
         const body = frame.contentDocument?.body;
         if (body)
            frame.style.height = Math.min(30_000, Math.max(120, body.scrollHeight + 24)) + 'px';
      };
      fit();
      for (const image of frame.contentDocument?.images ?? [])
         image.addEventListener('load', fit);
      new ResizeObserver(fit).observe(this.reader);
   }

   createInvitation(message) {
      const { method, event, myStatus } = message.invitation;
      const start = new Date(event.allDay ? event.start : event.start), end = new Date(event.end);
      const when = event.allDay ? format(start, { dateStyle: 'full' }) : `${format(start, { dateStyle: 'full' })}, ${formatTime(start)} – ${formatTime(end)} (${event.timeZone})`;

      const answer = status => attempt(async () => {
         await api('/event/answer', { folder: this.folder.path, uid: message.uid, status });
         toast(t(method === 'REQUEST' ? 'event.answerSent' : 'saved'));
         box.querySelector('.actions')?.replaceChildren(h('b', null, method === 'REQUEST' ? t('status.' + status) : t('saved')));
      });

      const actions = method === 'CANCEL' ? [h('span', null, t('event.cancelled')), button(t('event.remove'), () => answer('declined'))]
         : method === 'REPLY' ? [h('span', null, t('event.answered', displayName(message.from), t('status.' + (event.guests[0]?.status ?? 'needs-action')))), button(t('event.update'), () => answer('accepted'))]
            : [button(t('event.accept'), () => answer('accepted'), 'primary', 'check'), button(t('event.tentative'), () => answer('tentative'), '', 'question'), button(t('event.decline'), () => answer('declined'), '', 'close')];

      const box = h('section', { class: 'invitation' }, icon('calendar', 28),
         h('div', null, h('h2', null, event.title), h('p', null, when), event.location && h('p', null, icon('location', 16), ' ', event.location),
            myStatus && myStatus !== 'needs-action' && h('p', null, t('status.' + myStatus)), h('div', { class: 'actions' }, actions)));
      return box;
   }

   async addContact(address) {
      const words = address.name.split(' ');
      await attempt(async () => {
         await api('/contacts', { firstName: words[0] ?? '', lastName: words.slice(1).join(' '), emails: [address.email] });
         toast(t('saved'));
      });
   }

   // The text of the message has been made safe by the server.
   async readText(message, images) {
      const response = await fetch('/api/message/html?' + new URLSearchParams({ folder: this.folder.path, uid: message.uid, images }));
      const content = new DOMParser().parseFromString((await response.text()).replace(/<style>[^<]*<\/style>/, ''), 'text/html');
      // Pictures within the message can't be shown to others.
      content.querySelectorAll('img[src^="/api/"], img:not([src])').forEach(image => image.remove());
      return content.body.innerHTML;
   }

   async answer(message, mode) {
      await attempt(async () => {
         // An answer must not bring the pictures which report back to the sender with it.
         const text = await this.readText(message, mode === 'forward');
         const date = format(new Date(message.date), { dateStyle: 'long', timeStyle: 'short' });
         const escape = value => { const element = document.createElement('div'); element.textContent = value; return element.innerHTML; };
         const prefix = mode === 'forward' ? 'Tr: ' : 'Re: ';
         const subject = /^(re|tr|fw|fwd)\s*:/i.test(message.subject) && mode !== 'forward' ? message.subject : prefix + message.subject;

         if (mode === 'forward') {
            compose(this.user, {
               subject, source: { folder: this.folder.path, uid: message.uid, attachments: message.attachments },
               html: `<p><br></p><hr><p><b>${t('compose.forwarded')}</b><br>${t('compose.from')} : ${escape(`${displayName(message.from)} <${message.from.email}>`)}<br>${t('compose.date')} : ${escape(date)}<br>${t('compose.subject')} : ${escape(message.subject)}</p>${text}`
            }, () => this.refresh());
            return;
         }

         const own = this.user.user.toLowerCase();
         const sender = message.replyTo.length > 0 ? message.replyTo : [message.from];
         // An answer to an own message goes to those who have received it.
         const to = message.from.email.toLowerCase() === own ? message.to : sender;
         const others = mode === 'replyAll' ? [...message.to, ...message.cc].filter(item => item.email.toLowerCase() !== own && !to.some(other => other.email === item.email)) : [];

         compose(this.user, {
            to, cc: others, subject, inReplyTo: message.messageId, answered: { folder: this.folder.path, uid: message.uid },
            html: `<p><br></p><p>${escape(t('compose.wrote', date, displayName(message.from)))}</p><blockquote>${text}</blockquote>`
         }, () => this.refresh());
      });
   }

   async editDraft(message) {
      await attempt(async () => compose(this.user, {
         to: message.to, cc: message.cc, bcc: message.bcc, subject: message.subject, inReplyTo: message.inReplyTo, html: await this.readText(message, true), draft: message.uid,
         source: { folder: this.folder.path, uid: message.uid, attachments: message.attachments }
      }, () => this.refresh()));
   }
}
