// Copyright (c) 2026 Bastivan Consulting SAS.

import { addDays, api, attempt, button, checkbox, confirmDialog, dialog, displayName, field, format, formatAddress, formatTime, h, icon, iconButton, select, startOfDay, t, toLocalText, toast } from './core.js';
import { addressInput } from './compose.js';

const hourHeight = 48;
const timeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;

// Events which last all day are the same day everywhere, so the time zone is ignored.
const toDate = (text, allDay) => {
   if (!allDay)
      return new Date(text);
   const [year, month, day] = text.slice(0, 10).split('-').map(Number);
   return new Date(year, month - 1, day);
};

const startOfWeek = date => addDays(startOfDay(date), -((date.getDay() + 6) % 7));
const sameDay = (a, b) => startOfDay(a).getTime() === startOfDay(b).getTime();

export class CalendarPage {
   view = localStorage.getItem('calendar') ?? (innerWidth < 700 ? 'day' : 'week');
   date = startOfDay(new Date());
   events = [];

   constructor(user) {
      this.user = user;
      this.title = h('h1');
      this.views = h('div', { class: 'tabs', role: 'tablist' });
      this.small = h('div', { class: 'small-month' });
      this.content = h('div', { class: 'calendar-content' });

      this.element = h('div', { class: 'page calendar-page' },
         h('aside', { class: 'side' }, button(t('event.new'), () => this.create(), 'primary wide', 'plus'), this.small),
         h('section', { class: 'calendar-pane' },
            h('div', { class: 'calendar-tools' },
               button(t('event.today'), () => this.go(new Date())),
               iconButton('back', t('event.previous'), () => this.move(-1)), iconButton('next', t('event.next'), () => this.move(1)),
               this.title, h('span', { class: 'space' }), this.views,
               iconButton('plus', t('event.new'), () => this.create(), { class: 'icon-button only-medium' })),
            this.content));
   }

   async show() {
      await this.load();
   }

   hide() { }

   go(date) {
      this.date = startOfDay(date);
      return this.load();
   }

   move(direction) {
      const { date } = this;
      return this.go(this.view === 'month' ? new Date(date.getFullYear(), date.getMonth() + direction, 1) : addDays(date, direction * (this.view === 'week' ? 7 : 1)));
   }

   getRange() {
      switch (this.view) {
         case 'month': {
            const first = startOfWeek(new Date(this.date.getFullYear(), this.date.getMonth(), 1));
            return [first, addDays(first, 42)];
         }
         case 'week': {
            const first = startOfWeek(this.date);
            return [first, addDays(first, 7)];
         }
         default:
            return [this.date, addDays(this.date, 1)];
      }
   }

   async load() {
      const request = this.request = {};
      const [from, to] = this.getRange();
      this.render();

      await attempt(async () => {
         // A day more on both sides, because of the events which have no time zone.
         const events = await api('/events?' + new URLSearchParams({ from: addDays(from, -1).toISOString(), to: addDays(to, 1).toISOString() }));
         if (request !== this.request)
            return;
         this.events = events.map(event => ({ ...event, from: toDate(event.start, event.allDay), to: toDate(event.end, event.allDay) })).filter(event => event.from < to && (event.to > from || event.from >= from));
         this.render();
      });
   }

   render() {
      const [from, to] = this.getRange();
      const last = addDays(to, -1);

      this.title.textContent = this.view === 'month' ? format(this.date, { month: 'long', year: 'numeric' })
         : this.view === 'day' ? format(this.date, { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })
            : `${format(from, { day: 'numeric', month: from.getMonth() === last.getMonth() ? undefined : 'short' })} – ${format(last, { day: 'numeric', month: 'long', year: 'numeric' })}`;

      this.views.replaceChildren(...['day', 'week', 'month'].map(view => h('button', {
         type: 'button', role: 'tab', 'aria-selected': String(view === this.view),
         onclick: () => { this.view = view; localStorage.setItem('calendar', view); this.load(); }
      }, t(`event.${view}.view`))));

      this.renderSmall();
      if (this.view === 'month')
         this.renderMonth(from);
      else
         this.renderDays(from, this.view === 'week' ? 7 : 1);
   }

   renderSmall() {
      const month = new Date(this.date.getFullYear(), this.date.getMonth(), 1);
      const first = startOfWeek(month);
      const days = Array.from({ length: 42 }, (_, index) => addDays(first, index));

      this.small.replaceChildren(
         h('header', null, h('b', null, format(month, { month: 'long', year: 'numeric' })),
            iconButton('back', t('event.previous'), () => this.go(new Date(month.getFullYear(), month.getMonth() - 1, 1))), iconButton('next', t('event.next'), () => this.go(new Date(month.getFullYear(), month.getMonth() + 1, 1)))),
         h('div', { class: 'small-days' }, days.slice(0, 7).map(day => h('span', null, format(day, { weekday: 'narrow' }))),
            days.map(day => h('button', {
               type: 'button', 'aria-label': format(day, { dateStyle: 'full' }), onclick: () => this.go(day),
               class: [day.getMonth() !== month.getMonth() && 'other', sameDay(day, new Date()) && 'today', sameDay(day, this.date) && 'active'].filter(Boolean).join(' ')
            }, day.getDate()))));
   }

   createChip(event, showTime) {
      return h('button', {
         type: 'button', class: ['event', event.free && 'free', event.status === 'tentative' && 'tentative', event.allDay && 'all-day'].filter(Boolean).join(' '),
         title: `${event.title}\n${event.allDay ? t('event.allDay') : `${formatTime(event.from)} – ${formatTime(event.to)}`}${event.location ? '\n' + event.location : ''}`,
         onclick: click => { click.stopPropagation(); this.edit(event); }
      }, showTime && !event.allDay && h('time', null, formatTime(event.from)), h('b', null, event.title || t('message.noSubject')),
         event.repeats && icon('repeat', 13), !showTime && event.location && h('small', null, event.location));
   }

   getEvents(day) {
      const next = addDays(day, 1);
      return this.events.filter(event => event.from < next && (event.to > day || (event.to.getTime() === event.from.getTime() && event.from >= day)))
         .sort((a, b) => b.allDay - a.allDay || a.from - b.from);
   }

   renderMonth(first) {
      const days = Array.from({ length: 42 }, (_, index) => addDays(first, index));
      const max = innerWidth < 700 ? 2 : 3;

      this.content.replaceChildren(h('div', { class: 'month' },
         days.slice(0, 7).map(day => h('div', { class: 'month-title' }, format(day, { weekday: innerWidth < 700 ? 'narrow' : 'long' }))),
         days.map(day => {
            const events = this.getEvents(day);
            return h('div', {
               class: ['month-day', day.getMonth() !== this.date.getMonth() && 'other', sameDay(day, new Date()) && 'today'].filter(Boolean).join(' '),
               ondblclick: () => this.create(new Date(day.getFullYear(), day.getMonth(), day.getDate(), 9))
            },
               h('button', { type: 'button', class: 'number', 'aria-label': format(day, { dateStyle: 'full' }), onclick: () => { this.view = 'day'; this.go(day); } }, day.getDate()),
               events.slice(0, max).map(event => this.createChip(event, true)),
               events.length > max && h('button', { type: 'button', class: 'text-button', onclick: () => { this.view = 'day'; this.go(day); } }, innerWidth < 700 ? '+' + (events.length - max) : t('event.more', events.length - max)));
         })));
   }

   renderDays(first, count) {
      const days = Array.from({ length: count }, (_, index) => addDays(first, index));
      const hours = Array.from({ length: 24 }, (_, hour) => hour);
      const scroller = h('div', { class: 'hours' });
      const now = new Date();

      const columns = days.map(day => {
         const column = h('div', {
            class: 'day-column' + (sameDay(day, now) ? ' today' : ''),
            onclick: event => {
               if (event.target !== column)
                  return;
               const half = Math.floor((event.clientY - column.getBoundingClientRect().top) / hourHeight * 2);
               this.create(new Date(day.getFullYear(), day.getMonth(), day.getDate(), Math.floor(half / 2), half % 2 * 30));
            }
         });

         for (const { event, left, width } of this.arrange(this.getEvents(day).filter(item => !item.allDay))) {
            const start = Math.max(0, (event.from - day) / 3600000), end = Math.min(24, (event.to - day) / 3600000);
            const chip = this.createChip(event, false);
            chip.style.top = start * hourHeight + 'px';
            chip.style.height = Math.max(20, (end - start) * hourHeight - 2) + 'px';
            chip.style.left = left * 100 + '%';
            chip.style.width = `calc(${width * 100}% - 4px)`;
            column.append(chip);
         }

         if (sameDay(day, now)) {
            const line = h('div', { class: 'now' });
            line.style.top = (now.getHours() + now.getMinutes() / 60) * hourHeight + 'px';
            column.append(line);
         }
         return column;
      });

      scroller.append(h('div', { class: 'hour-names' }, hours.map(hour => h('span', null, hour === 0 ? '' : format(new Date(2000, 0, 1, hour), { hour: '2-digit', minute: '2-digit' })))), ...columns);

      const grid = h('div', { class: `days days-${count}` },
         h('div', { class: 'day-titles' }, h('span'), days.map(day => h('button', { type: 'button', class: sameDay(day, now) ? 'today' : '', onclick: () => { this.view = 'day'; this.go(day); } },
            h('small', null, format(day, { weekday: 'short' })), h('b', null, day.getDate())))),
         h('div', { class: 'all-day-row' }, h('span', null, ''), days.map(day => h('div', null, this.getEvents(day).filter(event => event.allDay).map(event => this.createChip(event, false))))),
         scroller);

      this.content.replaceChildren(grid);
      scroller.scrollTop = 7.5 * hourHeight;
   }

   // Events at the same time are shown beside each other.
   arrange(events) {
      const result = [];
      let group = [], end = 0;

      const finish = () => {
         const columns = [];
         for (const item of group) {
            let index = columns.findIndex(column => column <= item.from.getTime());
            if (index < 0)
               index = columns.length;
            columns[index] = item.to.getTime();
            item.column = index;
         }
         result.push(...group.map(event => ({ event, left: event.column / columns.length, width: 1 / columns.length })));
         group = [];
      };

      for (const event of events) {
         if (group.length > 0 && event.from.getTime() >= end) {
            finish();
            end = 0;
         }
         group.push(event);
         end = Math.max(end, event.to.getTime());
      }
      finish();
      return result;
   }

   create(start) {
      if (!start) {
         const now = new Date();
         start = sameDay(this.date, now) ? new Date(now.getFullYear(), now.getMonth(), now.getDate(), now.getHours() + 1) : new Date(this.date.getFullYear(), this.date.getMonth(), this.date.getDate(), 9);
      }
      return this.openForm(null, {
         title: '', location: '', description: '', start: toLocalText(start), end: toLocalText(new Date(start.getTime() + 3600000)), allDay: false, timeZone, recurrence: null,
         guests: [], changes: [], reminder: 15, free: false, private: false
      });
   }

   async edit(occurrence) {
      const event = await attempt(() => api('/event?id=' + occurrence.id));
      if (event)
         await this.openForm(occurrence, event);
   }

   async openForm(occurrence, event) {
      const readOnly = event.organizer && event.organizer.email.toLowerCase() !== this.user.user.toLowerCase();
      const title = h('input', { value: event.title, maxLength: 500, class: 'event-title', placeholder: t('event.title'), 'aria-label': t('event.title') });
      const location = h('input', { value: event.location, maxLength: 500 });
      const lastDay = event.allDay ? toLocalText(addDays(toDate(event.end, true), -1)) : event.end;
      const startDay = h('input', { type: 'date', value: event.start.slice(0, 10), 'aria-label': t('event.start'), required: true });
      const startTime = h('input', { type: 'time', value: event.allDay ? '09:00' : event.start.slice(11, 16), 'aria-label': t('event.start') });
      const endDay = h('input', { type: 'date', value: lastDay.slice(0, 10), 'aria-label': t('event.end'), required: true });
      const endTime = h('input', { type: 'time', value: event.allDay ? '10:00' : event.end.slice(11, 16), 'aria-label': t('event.end') });
      const allDay = checkbox(t('event.allDay'), event.allDay, () => { startTime.hidden = endTime.hidden = allDay.input.checked; });
      startTime.hidden = endTime.hidden = event.allDay;

      // The end moves together with the start.
      let previous = new Date(`${startDay.value}T${startTime.value}`);
      for (const input of [startDay, startTime]) {
         input.addEventListener('change', () => {
            const current = new Date(`${startDay.value}T${startTime.value}`), end = new Date(`${endDay.value}T${endTime.value}`);
            if (isNaN(current) || isNaN(end))
               return;
            const moved = toLocalText(new Date(end.getTime() + (current - previous)));
            endDay.value = moved.slice(0, 10);
            endTime.value = moved.slice(11, 16);
            previous = current;
         });
      }

      const choice = this.getRepeatChoice(event.recurrence);
      const until = h('input', { type: 'date', value: event.recurrence?.until?.slice(0, 10) ?? '' });
      const untilField = field(t('event.until'), until);
      const repeat = select([['never', t('event.never')], ['daily', t('event.daily')], ['weekdays', t('event.weekdays')], ['weekly', t('event.weekly')], ['biweekly', t('event.biweekly')],
         ['monthly', t('event.monthly')], ['yearly', t('event.yearly')], ...(choice === 'custom' ? [['custom', t('event.custom')]] : [])], choice, () => { untilField.hidden = repeat.value === 'never' || repeat.value === 'custom'; });
      untilField.hidden = choice === 'never' || choice === 'custom';

      const reminders = [['', t('event.noReminder')], [0, t('event.atStart')], [5, t('event.minutes', 5)], [15, t('event.minutes', 15)], [30, t('event.minutes', 30)], [60, t('event.hour')], [1440, t('event.day')]];
      if (event.reminder != null && !reminders.some(([value]) => value === event.reminder))
         reminders.push([event.reminder, t('event.minutes', event.reminder)]);
      const reminder = select(reminders, event.reminder ?? '');

      const guests = addressInput(event.guests.map(guest => formatAddress(guest)).join(', '), t('event.guests'));
      const description = h('textarea', { rows: 4, maxLength: 50000 }, event.description);
      description.value = event.description;
      const free = checkbox(t('event.free'), event.free), hidden = checkbox(t('event.private'), event.private);

      const content = h('div', { class: 'form' }, readOnly && h('p', { class: 'notice' }, t('event.readOnly')), title,
         h('div', { class: 'times' }, startDay, startTime, h('span', null, '–'), endDay, endTime, allDay),
         h('div', { class: 'columns' }, field(t('event.repeat'), repeat), untilField), field(t('event.location'), location),
         field(t('event.guests'), guests.element, t('event.guestsHelp')),
         event.guests.length > 0 && h('ul', { class: 'guests' }, event.organizer && h('li', null, h('b', null, displayName(event.organizer)), ' ', h('small', null, t('event.organizer'))),
            event.guests.map(guest => h('li', null, displayName(guest), ' ', h('small', { class: 'status-' + guest.status }, t('status.' + guest.status))))),
         field(t('event.reminder'), reminder), field(t('event.description'), description), h('div', { class: 'columns' }, free, hidden));

      if (readOnly) {
         for (const control of content.querySelectorAll('input, select, textarea'))
            control.disabled = true;
      }

      const save = async () => {
         const start = allDay.input.checked ? `${startDay.value}T00:00:00` : `${startDay.value}T${startTime.value}:00`;
         const end = allDay.input.checked ? toLocalText(addDays(toDate(endDay.value, true), 1)) : `${endDay.value}T${endTime.value}:00`;

         if (!startDay.value || !endDay.value || !title.value.trim() || end < start) {
            toast(t('error.badEvent'), 'error');
            return false;
         }

         const emails = this.readGuests(guests.input.value);
         if (!emails) {
            toast(t('error.badAddress'), 'error');
            return false;
         }

         const recurrence = this.createRecurrence(repeat.value, event.recurrence, toDate(start.slice(0, 10), true), until.value);
         // Single events which were changed belong to the old times.
         const keep = start === event.start && JSON.stringify(recurrence) === JSON.stringify(event.recurrence);

         const data = {
            ...event, title: title.value.trim(), location: location.value.trim(), description: description.value, start, end, allDay: allDay.input.checked,
            timeZone: allDay.input.checked ? 'UTC' : event.allDay ? timeZone : event.timeZone, recurrence, changes: keep ? event.changes : [],
            guests: emails.map(guest => event.guests.find(other => other.email.toLowerCase() === guest.email.toLowerCase()) ?? { ...guest, status: 'needs-action' }),
            reminder: reminder.value === '' ? null : Number(reminder.value), free: free.input.checked, private: hidden.input.checked
         };

         return await attempt(async () => {
            await api('/event', { id: occurrence?.id ?? null, event: data, notify: true });
            toast(t('saved'));
            return true;
         }) ?? false;
      };

      const result = await dialog(t(occurrence ? 'event.edit' : 'event.new'), content, [
         occurrence && { text: t('delete'), kind: 'danger left', action: () => this.remove(occurrence, event) },
         { text: t(readOnly ? 'close' : 'cancel'), action: () => null },
         !readOnly && { text: t('save'), kind: 'primary', action: save }
      ].filter(Boolean), 'wide');

      if (result)
         await this.load();
   }

   readGuests(text) {
      const guests = [];
      for (const part of text.split(/[,;](?=(?:[^"]*"[^"]*")*[^"]*$)/).map(item => item.trim()).filter(Boolean)) {
         const match = /^(?:"?([^"<]*)"?\s*)?<([^<>\s]+@[^<>\s]+)>$/.exec(part) ?? (/^[^<>\s]+@[^<>\s]+$/.test(part) ? [part, '', part] : null);
         if (!match)
            return null;
         guests.push({ name: (match[1] ?? '').trim(), email: match[2] });
      }
      return guests;
   }

   getRepeatChoice(rule) {
      if (!rule)
         return 'never';
      if (rule.count)
         return 'custom';
      const days = [...rule.days ?? []].sort().join('');
      if (rule.frequency === 'daily' && rule.interval === 1)
         return 'daily';
      if (rule.frequency === 'weekly' && rule.interval === 1 && days === '12345')
         return 'weekdays';
      if (rule.frequency === 'weekly' && days.length <= 1 && rule.interval <= 2)
         return rule.interval === 1 ? 'weekly' : 'biweekly';
      if (!rule.days && rule.interval === 1 && (rule.frequency === 'monthly' || rule.frequency === 'yearly'))
         return rule.frequency;
      return 'custom';
   }

   createRecurrence(choice, existing, start, until) {
      const rule = { frequency: choice, interval: 1, days: null, monthDay: null, week: null, month: null, until: until ? `${until}T23:59:59` : null, count: null };
      switch (choice) {
         case 'never': return null;
         case 'custom': return existing;
         case 'daily': return rule;
         case 'weekdays': return { ...rule, frequency: 'weekly', days: [1, 2, 3, 4, 5] };
         case 'weekly': return { ...rule, days: [start.getDay()] };
         case 'biweekly': return { ...rule, frequency: 'weekly', interval: 2, days: [start.getDay()] };
         case 'monthly': return { ...rule, monthDay: start.getDate() };
         default: return { ...rule, monthDay: start.getDate(), month: start.getMonth() + 1 };
      }
   }

   async remove(occurrence, event) {
      let original = null;

      if (event.recurrence) {
         const answer = await dialog(t('delete'), h('p', null, t('event.deleteSeries')), [
            { text: t('cancel'), action: () => null }, { text: t('event.deleteOne'), kind: 'danger', action: () => 'one' }, { text: t('event.deleteAll'), kind: 'danger', action: () => 'all' }]);
         if (answer !== 'one' && answer !== 'all')
            return false;
         if (answer === 'one')
            original = occurrence.original;
      } else if (!await confirmDialog(t('delete'), t('event.deleteText'), t('delete')))
         return false;

      return await attempt(async () => {
         await api('/event/delete', { id: occurrence.id, event: null, notify: true, occurrence: original });
         toast(t('deleted'));
         return true;
      }) ?? false;
   }
}
