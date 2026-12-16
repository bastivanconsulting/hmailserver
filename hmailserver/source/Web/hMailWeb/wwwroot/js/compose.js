// Copyright (c) 2026 Bastivan Consulting SAS.

import { api, attempt, button, confirmDialog, formatAddress, formatSize, formatTime, h, icon, iconButton, promptDialog, t, toast } from './core.js';

const draftDelay = 5000;

let contacts = null;

// Contacts are read again the next time, since they may have been changed.
async function loadContacts() {
   contacts = null;
   contacts = await api('/contacts').catch(() => []);
}

// An input for addresses, which suggests contacts.
export function addressInput(value, label) {
   const input = h('input', { value, 'aria-label': label, autocomplete: 'off', spellcheck: false, role: 'combobox', 'aria-expanded': 'false' });
   const list = h('div', { class: 'suggestions', role: 'listbox', hidden: true });
   let active = -1;

   const choose = text => {
      const start = input.value.lastIndexOf(',', input.value.length) + 1;
      input.value = (input.value.slice(0, start) + (start > 0 ? ' ' : '') + text + ', ');
      close();
      input.focus();
      input.dispatchEvent(new Event('input', { bubbles: true }));
   };

   const close = () => {
      list.hidden = true;
      active = -1;
      input.setAttribute('aria-expanded', 'false');
   };

   input.addEventListener('input', () => {
      const word = input.value.slice(input.value.lastIndexOf(',') + 1).trim().toLowerCase();
      const found = word.length < 1 ? [] : (contacts ?? []).flatMap(contact => contact.emails.map(email => ({ name: `${contact.firstName} ${contact.lastName}`.trim() || contact.company, email })))
         .filter(item => item.name.toLowerCase().includes(word) || item.email.toLowerCase().includes(word)).slice(0, 8);

      list.replaceChildren(...found.map(item => h('button', { type: 'button', role: 'option', tabIndex: -1, onpointerdown: event => { event.preventDefault(); choose(formatAddress(item)); } },
         h('b', null, item.name || item.email), h('small', null, item.email))));
      list.hidden = found.length === 0;
      active = -1;
      input.setAttribute('aria-expanded', String(found.length > 0));
   });

   input.addEventListener('keydown', event => {
      if (list.hidden)
         return;
      const options = [...list.children];
      if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
         event.preventDefault();
         active = (active + (event.key === 'ArrowDown' ? 1 : -1) + options.length) % options.length;
         options.forEach((option, index) => option.classList.toggle('active', index === active));
      } else if ((event.key === 'Enter' || event.key === 'Tab') && active >= 0) {
         event.preventDefault();
         options[active].dispatchEvent(new PointerEvent('pointerdown', { cancelable: true }));
      } else if (event.key === 'Escape') {
         event.stopPropagation();
         close();
      }
   });
   input.addEventListener('blur', close);

   return { input, element: h('div', { class: 'address-input' }, input, list) };
}

// Resolves when the message before it was closed, since there is room for one.
export async function compose(user, message, onclose) {
   const open = document.querySelector('.compose');
   if (open && !await open.closeMessage())
      return;

   loadContacts();
   document.body.classList.remove('show-side');

   const to = addressInput((message.to ?? []).map(formatAddress).join(', '), t('message.to'));
   const cc = addressInput((message.cc ?? []).map(formatAddress).join(', '), t('message.cc'));
   const bcc = addressInput((message.bcc ?? []).map(formatAddress).join(', '), t('message.bcc'));
   const subject = h('input', { value: message.subject ?? '', 'aria-label': t('compose.subject'), placeholder: t('compose.subject'), maxLength: 900 });
   const editor = h('div', { class: 'editor', contenteditable: 'true', role: 'textbox', 'aria-multiline': 'true', 'aria-label': t('compose.body') });
   const files = h('div', { class: 'attachments' });
   const state = h('span', { class: 'draft-state', role: 'status' });
   const picker = h('input', { type: 'file', multiple: true, hidden: true });

   // The server has removed everything from the text which could do harm.
   editor.innerHTML = message.html ?? (user.signature ? `<p><br></p><p><br></p>${user.signature}` : '<p><br></p>');

   let attachments = [];
   let sourceParts = [...message.source?.attachments ?? []];
   let draft = message.draft;
   let timer = null;
   let busy = Promise.resolve();
   let changed = false;

   const row = (label, control, ...extra) => h('div', { class: 'compose-row' }, h('span', null, label), control, extra);
   const ccRow = row(t('message.cc'), cc.element), bccRow = row(t('message.bcc'), bcc.element);
   ccRow.hidden = !cc.input.value;
   bccRow.hidden = !bcc.input.value;

   const format = (name, command) => iconButton(name, t('compose.' + name), () => {
      editor.focus();
      document.execCommand(command);
   }, { onpointerdown: event => event.preventDefault() });

   const send = button(t('compose.send'), () => submit(), 'primary', 'sent');

   const element = h('div', { class: 'compose', role: 'dialog', 'aria-label': t('message.new') },
      h('header', null, h('h2', null, message.subject || t('message.new')), state, iconButton('close', t('close'), () => close())),
      row(t('message.to'), to.element,
         h('button', { type: 'button', class: 'text-button', onclick: event => { ccRow.hidden = bccRow.hidden = false; event.currentTarget.remove(); cc.input.focus(); } }, `${t('message.cc')} ${t('message.bcc')}`)),
      ccRow, bccRow,
      h('div', { class: 'compose-row' }, subject),
      files, editor,
      h('footer', null, send,
         h('div', { class: 'format' }, format('bold', 'bold'), format('italic', 'italic'), format('underline', 'underline'), format('bullets', 'insertUnorderedList'), format('numbers', 'insertOrderedList'),
            iconButton('link', t('compose.link'), addLink, { onpointerdown: event => event.preventDefault() })),
         iconButton('attachment', t('compose.attach'), () => picker.click()), picker,
         h('span', { class: 'space' }), iconButton('trash', t('compose.discard'), discard)));

   async function addLink() {
      const selection = getSelection();
      const range = selection.rangeCount > 0 && editor.contains(selection.anchorNode) ? selection.getRangeAt(0).cloneRange() : null;
      const url = await promptDialog(t('compose.link'), 'https://', 'https://');
      if (!url || !/^(https?:\/\/|mailto:)\S+$/i.test(url))
         return;
      editor.focus();
      if (range) {
         selection.removeAllRanges();
         selection.addRange(range);
      }
      if (selection.isCollapsed)
         document.execCommand('insertText', false, url);
      else
         document.execCommand('createLink', false, url);
   }

   function renderFiles() {
      const item = (name, size, remove) => h('span', { class: 'attachment' }, icon('attachment'), h('span', null, h('b', null, name), h('small', null, formatSize(size))), iconButton('close', t('delete'), remove));
      files.replaceChildren(
         ...sourceParts.map(part => item(part.name, part.size, () => { sourceParts = sourceParts.filter(other => other !== part); renderFiles(); change(); })),
         ...attachments.map(file => item(file.name, file.size, () => { attachments = attachments.filter(other => other !== file); renderFiles(); change(); })));
   }

   function addFiles(list) {
      const size = [...attachments, ...list, ...sourceParts].reduce((sum, file) => sum + file.size, 0);
      // Files become a third larger when they are sent.
      if (size * 1.37 > user.maxMegabytes * 1024 * 1024) {
         toast(t('compose.tooLarge', Math.floor(user.maxMegabytes / 1.37)), 'error');
         return;
      }
      attachments.push(...list);
      renderFiles();
      change();
   }

   picker.addEventListener('change', () => { addFiles([...picker.files]); picker.value = ''; });
   element.addEventListener('dragover', event => { if (event.dataTransfer.types.includes('Files')) event.preventDefault(); });
   element.addEventListener('drop', event => {
      if (event.dataTransfer.files.length > 0) {
         event.preventDefault();
         addFiles([...event.dataTransfer.files]);
      }
   });
   // Text from other programs brings its whole appearance with it.
   editor.addEventListener('paste', event => {
      const pasted = [...event.clipboardData.files];
      event.preventDefault();
      if (pasted.length > 0)
         addFiles(pasted);
      else
         document.execCommand('insertText', false, event.clipboardData.getData('text/plain'));
   });

   function change() {
      changed = true;
      clearTimeout(timer);
      timer = setTimeout(saveDraft, draftDelay);
   }
   element.addEventListener('input', change);

   function createForm() {
      const form = new FormData();
      form.set('name', user.name ?? '');
      form.set('to', to.input.value.replace(/[,\s]+$/, ''));
      form.set('cc', cc.input.value.replace(/[,\s]+$/, ''));
      form.set('bcc', bcc.input.value.replace(/[,\s]+$/, ''));
      form.set('subject', subject.value);
      form.set('html', editor.innerHTML);
      form.set('inReplyTo', message.inReplyTo ?? '');
      if (draft)
         form.set('draft', draft);
      if (message.answered) {
         form.set('answeredFolder', message.answered.folder);
         form.set('answeredUid', message.answered.uid);
      }
      if (message.source && sourceParts.length > 0) {
         form.set('sourceFolder', message.source.folder);
         form.set('sourceUid', message.source.uid);
         for (const part of sourceParts)
            form.append('sourceParts', part.part);
      }
      for (const file of attachments)
         form.append('file', file, file.name);
      return form;
   }

   // One request at a time, since each of them replaces the draft of the one before.
   function saveDraft() {
      clearTimeout(timer);
      if (!changed)
         return busy;

      busy = busy.then(async () => {
         changed = false;
         // In the same order as in the message.
         const sent = [...attachments, ...sourceParts];
         try {
            const result = await api('/draft', createForm());
            draft = result.uid;
            message.source = { folder: result.folder, uid: result.uid };

            // The files are now in the draft. Others may have been added or removed in the meantime.
            const current = new Set([...attachments, ...sourceParts]);
            attachments = attachments.filter(file => !sent.includes(file));
            sourceParts = result.attachments.filter((_, index) => result.attachments.length !== sent.length || current.has(sent[index]));
            renderFiles();
            state.textContent = t('compose.draftSaved', formatTime(new Date()));
         } catch {
            // Tried again after the next change. The user is asked when the window is closed.
            state.textContent = '';
            changed = true;
         }
      });
      return busy;
   }

   async function submit() {
      if (!to.input.value.trim() && !cc.input.value.trim() && !bcc.input.value.trim()) {
         toast(t('error.noRecipients'), 'error');
         return;
      }
      if (!subject.value.trim() && !await confirmDialog(t('compose.send'), t('compose.noSubject'), t('compose.sendAnyway')))
         return;

      const written = editor.innerText.split(/\n(?:Le .* a écrit :|On .* wrote:)/)[0];
      if (attachments.length + sourceParts.length === 0 && !message.inReplyTo && /pi[èe]ces? jointe|ci-joint|attached|attachment/i.test(written) &&
         !await confirmDialog(t('compose.send'), t('compose.forgotten'), t('compose.sendAnyway')))
         return;

      clearTimeout(timer);
      send.disabled = true;
      state.textContent = t('compose.sending');
      await busy;

      const sent = await attempt(() => api('/send', createForm()));
      send.disabled = false;
      state.textContent = '';
      if (sent) {
         toast(t(sent.saved ? 'compose.sent' : 'compose.noCopy'), sent.saved ? '' : 'error');
         remove();
      }
   }

   // Returns false if the user goes on writing.
   async function close() {
      await saveDraft();
      if (changed && !await confirmDialog(t('message.new'), t('compose.notSaved'), t('compose.closeAnyway')))
         return false;
      remove();
      return true;
   }
   element.closeMessage = close;

   async function discard() {
      if ((changed || draft) && !await confirmDialog(t('compose.discard'), t('compose.discardText'), t('compose.discard')))
         return;
      clearTimeout(timer);
      await busy;
      await attempt(async () => {
         if (draft) {
            const folder = (await api('/folders')).find(item => item.role === 'drafts');
            await api('/messages/move', { folder: folder.path, uids: [draft], target: '@trash' });
         }
      });
      remove();
   }

   function remove() {
      clearTimeout(timer);
      changed = false;
      removeEventListener('beforeunload', warn);
      element.remove();
      onclose?.();
   }

   const warn = event => { if (changed) event.preventDefault(); };
   addEventListener('beforeunload', warn);

   document.body.append(element);
   renderFiles();

   if (to.input.value) {
      editor.focus();
      getSelection().collapse(editor.firstChild ?? editor, 0);
   } else
      to.input.focus();
}
