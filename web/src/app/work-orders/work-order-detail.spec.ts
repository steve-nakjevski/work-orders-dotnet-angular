import { HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatSelectHarness } from '@angular/material/select/testing';
import { Router } from '@angular/router';
import {
  answerToken,
  manager,
  nextRequestTo,
  settle,
  technician,
  TECHNICIANS_URL,
} from '../testing/http';
import {
  allowed,
  ASSIGNEE_URL,
  detail,
  DetailPage,
  LINE_URL,
  LINES_URL,
  NOTES_URL,
  ORDER_ID,
  ORDER_URL,
  provideDetailPage,
  STALE,
  STATUS_URL,
} from '../testing/work-order-detail';
import { NORA, staff } from '../testing/work-order-list';
import { ListAddress } from '../core/list-address';

describe('WorkOrderDetail', () => {
  let http: HttpTestingController;
  let page: DetailPage;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: provideDetailPage() });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const openRequests = () => http.match(() => true).filter((request) => !request.cancelled);

  /** Fills the dialog for a labour line and sends it. The answer is left to the test. */
  const sendLabourLine = async () => {
    await page.click('Add labour');
    await page.dialog.type('Description', 'Replace the hose');
    await page.dialog.type('Quantity', '0.5');
    await page.dialog.type('Unit price', '60');
    page.dialog.button('Add').click();
  };

  describe('loading', () => {
    it('says that it loads until the order is there', async () => {
      page = await DetailPage.open();

      expect(page.root.querySelector('app-loading [role="status"]')?.textContent).toBe(
        'Loading...',
      );

      await page.answer(ORDER_URL, detail());
      expect(page.root.querySelector('app-loading')).toBeNull();
      expect(page.root.querySelector('h1')?.textContent).toContain('WO-000123');
    });

    it('says so when the order could not be loaded, and can be tried again', async () => {
      page = await DetailPage.open();
      await page.refuse(ORDER_URL, 500);

      expect(page.alerts()).toEqual(['The work order could not be loaded.']);

      page.button('Retry').click();
      await page.answer(ORDER_URL, detail());
      expect(page.text).toContain('Washing machine does not drain');
    });

    it("shows a not found page for an order that is gone or not the user's", async () => {
      page = await DetailPage.open(technician);
      await page.refuse(ORDER_URL, 404, { code: 'work_order.not_found' });

      expect(page.root.querySelector('h1')?.textContent).toBe('Work order not found');
      expect(page.link('Go to the work orders').getAttribute('href')).toBe('/work-orders');
    });
  });

  describe('the order', () => {
    it('shows the order, the customer, the lines with totals in EUR, the notes and the history', async () => {
      page = await DetailPage.show();

      expect(page.section('Order').text).toContain('Washing machine WM 500');
      expect(page.section('Order').text).toContain('Timo Berg');
      expect(page.section('Customer').text).toContain('Bakery Sommer');
      expect(page.section('Customer').text).toContain('office@bakery-sommer.example.com');
      expect(page.section('Labour and parts').text).toContain('Clean the drain pump');
      expect(page.section('Labour and parts').text).toContain('1.5 x €60.00');
      expect(page.section('Labour and parts').text).toContain('Total €90.00');
      expect(page.section('Notes').text).toContain('Pump is blocked.');
      expect(page.section('History').text).toContain('Assigned to Timo Berg');
    });

    it('shows the date and the time of notes and history', async () => {
      page = await DetailPage.show();

      expect(page.section('Notes').text).toMatch(/Mar 12, 2026, \d\d:\d\d/);
      expect(page.section('History').text).toMatch(/Mar 11, 2026, \d\d:\d\d/);
    });

    it('shows in the header how far the order is', async () => {
      page = await DetailPage.show();

      const current = page.root.querySelector('header [aria-current="step"]');
      expect(current?.querySelector('.name')?.textContent).toBe('In progress');
      expect(page.root.querySelectorAll('header ol li').length).toBe(5);
    });

    it('shows no steps for a cancelled order, but when and why it was cancelled', async () => {
      const order = detail();
      const cancel = {
        ...order.history[1],
        id: 'h3',
        action: 'cancel',
        fromStatus: 'assigned' as const,
        toStatus: 'cancelled' as const,
        toTechnicianName: null,
        comment: 'The customer bought a new machine.',
        changedAt: '2026-03-12T10:00:00Z',
      };
      page = await DetailPage.show(
        detail({ status: 'cancelled', history: [...order.history, cancel] }),
      );

      const header = page.root.querySelector('header');
      const text = header?.textContent.replace(/\s+/g, ' ');
      expect(header?.querySelector('ol')).toBeNull();
      expect(text).toContain('Cancelled on Mar 12, 2026');
      expect(text).toContain('The customer bought a new machine.');
    });

    it('gives each entry of the history the picture of its action, in the order of the server', async () => {
      page = await DetailPage.show();

      const marks = Array.from(page.section('History').root.querySelectorAll('li .mark'));
      expect(
        marks.map((mark) => mark.querySelector('app-icon')?.getAttribute('data-icon')),
      ).toEqual(['add', 'person_add']);
      expect(marks.every((mark) => mark.getAttribute('aria-hidden') === 'true')).toBe(true);
    });

    it('lets a long email break after the @ and at a dot, and nowhere adds a character', async () => {
      page = await DetailPage.show();

      const rows = Array.from(page.section('Customer').root.querySelectorAll('dl div'));
      const email = rows.find((row) => row.querySelector('dt')?.textContent === 'Email');
      const value = email?.querySelector('dd');
      expect(value?.textContent).toBe('office@bakery-sommer.example.com');

      const marked = Array.from(value?.querySelectorAll('span, wbr') ?? [])
        .map((node) => (node.tagName === 'WBR' ? '|' : node.textContent))
        .join('');
      expect(marked).toBe('office@|bakery-sommer|.example|.com|');
    });

    it('has no email row when the server sends none, as for a technician', async () => {
      const order = detail();
      page = await DetailPage.show(
        { ...order, customer: { ...order.customer, email: null } },
        technician,
      );

      expect(page.section('Customer').text).toContain('030 555 01 01');
      expect(page.section('Customer').text).not.toContain('Email');
    });
  });

  describe('actions', () => {
    it('shows a button for each allowed action in the order of the server, for a manager', async () => {
      page = await DetailPage.show(
        detail({ allowedActions: allowed('reassign', 'unassign', 'cancel') }),
      );

      expect(page.actions()).toEqual(['Reassign', 'Unassign', 'Cancel order']);
    });

    it('shows the buttons of a technician', async () => {
      page = await DetailPage.show(
        detail({ allowedActions: allowed('waitForParts', 'complete') }),
        technician,
      );

      expect(page.actions()).toEqual(['Wait for parts', 'Complete']);
    });

    // Only the look. Which buttons there are is the answer of the server.
    it('fills the button of the step forward and makes Cancel order a quiet one', async () => {
      page = await DetailPage.show(
        detail({ allowedActions: allowed('waitForParts', 'complete', 'cancel') }),
      );

      const filled = Array.from(page.root.querySelectorAll('.actions .mat-mdc-unelevated-button'));
      expect(filled.map((button) => button.textContent?.trim())).toEqual(['Complete']);
      expect(page.button('Wait for parts').classList).toContain('mat-mdc-outlined-button');
      expect(page.button('Cancel order').classList).toContain('mat-mdc-button');
    });

    it('has no button without an allowed action', async () => {
      page = await DetailPage.show(detail({ allowedActions: [] }));

      expect(page.actions()).toEqual([]);
    });

    it('links to the edit page when the order may be edited', async () => {
      page = await DetailPage.show(detail({ status: 'closed', allowedActions: allowed('edit') }));

      expect(page.link('Edit').getAttribute('href')).toBe(`/work-orders/${ORDER_ID}/edit`);
    });

    it('has no Edit link without the edit action', async () => {
      page = await DetailPage.show(detail({ status: 'new', allowedActions: allowed('start') }));

      expect(page.root.querySelector('.actions a')).toBeNull();
    });

    it('shows nothing for an action name it does not know', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('teleport', 'start') }));

      expect(page.actions()).toEqual(['Start']);
    });

    it('keeps the actions that open a section out of the row of buttons', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('addNote', 'editLines') }));

      expect(page.actions()).toEqual([]);
    });

    it('sends an action without a comment straight away, with the version of the order', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('start') }));

      page.button('Start').click();
      const request = await page.answer(STATUS_URL, detail());

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({ action: 'start', comment: null, version: 7 });
    });

    it('shows the order from the answer, with its new buttons and version', async () => {
      page = await DetailPage.show(
        detail({ status: 'assigned', allowedActions: allowed('start') }),
      );

      page.button('Start').click();
      await page.answer(
        STATUS_URL,
        detail({ status: 'inProgress', version: 8, allowedActions: allowed('complete') }),
      );

      expect(page.actions()).toEqual(['Complete']);
      expect(page.root.querySelector('header app-status-label')?.textContent).toBe('In progress');

      page.button('Complete').click();
      const next = await page.answer(STATUS_URL, detail({ version: 9 }));
      expect(next.request.body.version).toBe(8);
    });

    it('sends one request for a double click', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('start') }));

      page.button('Start').click();
      page.button('Start').click();
      await settle();

      const sent = openRequests();
      expect(sent).toHaveLength(1);
      sent[0].flush(detail());
      await page.rest();
    });

    it('shows the message of the server near the buttons when a rule refuses the action', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('complete') }));

      page.button('Complete').click();
      await page.refuse(STATUS_URL, 409, {
        code: 'work_order.labour_required',
        detail: 'The order needs at least one labour line.',
      });

      expect(page.alerts()).toEqual(['The order needs at least one labour line.']);
      expect(page.root.querySelector('header [role="alert"]')).not.toBeNull();
    });

    it('says that someone else changed the order and reloads only when asked', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('start') }));

      page.button('Start').click();
      await page.refuse(STATUS_URL, 409, STALE);

      expect(page.alerts()).toEqual(['Someone else changed this order.']);
      expect(openRequests()).toHaveLength(0);

      page.button('Reload').click();
      await page.answer(ORDER_URL, detail({ version: 8, allowedActions: allowed('complete') }));

      expect(page.alerts()).toEqual([]);
      expect(page.actions()).toEqual(['Complete']);
    });

    it('does not say that a change failed when the server gave no answer', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('start') }));

      page.button('Start').click();
      (await nextRequestTo(STATUS_URL)).error(new ProgressEvent('error'));
      await page.harness.fixture.whenStable();

      expect(page.alerts()).toEqual(['No answer from the server. Reload to see if it was saved.']);
      expect(openRequests()).toHaveLength(0);

      page.button('Reload').click();
      await page.answer(ORDER_URL, detail({ status: 'inProgress', allowedActions: [] }));
      expect(page.alerts()).toEqual([]);
    });

    it('does not say that a change failed when the server answered with an error of its own', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('start') }));

      page.button('Start').click();
      await page.refuse(STATUS_URL, 500);

      expect(page.alerts()).toEqual([
        'The server reported an error. It may have been saved. Reload to see.',
      ]);
      expect(openRequests()).toHaveLength(0);

      page.button('Reload').click();
      await page.answer(ORDER_URL, detail({ status: 'inProgress', allowedActions: [] }));
      expect(page.alerts()).toEqual([]);
    });

    it('keeps the order and says so when Reload gets no answer either', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('start') }));
      page.button('Start').click();
      (await nextRequestTo(STATUS_URL)).error(new ProgressEvent('error'));
      await page.rest();

      page.button('Reload').click();
      (await nextRequestTo(ORDER_URL)).error(new ProgressEvent('error'));
      await page.rest();

      expect(page.root.querySelector('h1')?.textContent).toBe('Work order WO-000123');
      expect(page.alerts()).toEqual([
        'No answer from the server. Reload to see if it was saved.',
        "The server still can't be reached. Try Reload again.",
      ]);

      page.button('Reload').click();
      await page.answer(ORDER_URL, detail({ status: 'inProgress', allowedActions: [] }));
      expect(page.alerts()).toEqual([]);
    });

    it("turns into the not found page when the order is no longer the technician's", async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('start') }), technician);

      page.button('Start').click();
      await page.refuse(STATUS_URL, 404, { code: 'work_order.not_found' });

      expect(page.root.querySelector('h1')?.textContent).toBe('Work order not found');
    });
  });

  describe('the message near the buttons', () => {
    const NO_LABOUR = 'The order needs at least one labour line.';
    const order = () =>
      detail({ allowedActions: allowed('complete', 'reassign', 'editLines', 'addNote') });
    const message = () =>
      Array.from(page.root.querySelectorAll('header [role="alert"]')).map((alert) =>
        alert.textContent?.trim(),
      );

    const sendNora = async () => {
      page.button('Reassign').click();
      (await nextRequestTo(TECHNICIANS_URL)).flush(staff);
      await page.harness.fixture.whenStable();
      const select = await page.loader.getHarness(MatSelectHarness);
      await select.clickOptions({ text: 'Nora Falk' });
      page.dialog.button('Reassign').click();
    };

    beforeEach(async () => {
      page = await DetailPage.show(order());
      page.button('Complete').click();
      await page.refuse(STATUS_URL, 409, {
        code: 'work_order.labour_required',
        detail: NO_LABOUR,
      });
      expect(message()).toEqual([NO_LABOUR]);
    });

    it('goes away after a line was added', async () => {
      await sendLabourLine();
      await page.answer(LINES_URL, order());

      expect(message()).toEqual([]);
    });

    it('goes away after a note was added', async () => {
      const notes = page.section('Notes');
      await notes.type('New note', 'Called the customer.');
      notes.button('Add note').click();
      await page.answer(NOTES_URL, order());

      expect(message()).toEqual([]);
    });

    it('goes away after the order was assigned', async () => {
      await sendNora();
      await page.answer(ASSIGNEE_URL, order());

      expect(message()).toEqual([]);
    });

    it('goes away after a status change', async () => {
      page.button('Complete').click();
      await page.answer(STATUS_URL, detail({ status: 'completed' }));

      expect(message()).toEqual([]);
    });

    it('stays when a later change did not work', async () => {
      await sendNora();
      await page.refuse(ASSIGNEE_URL, 409, {
        code: 'work_order.technician_not_available',
        detail: 'The order can be assigned only to an active technician.',
      });
      await page.dialog.click('Back');

      expect(page.dialog.isOpen).toBe(false);
      expect(message()).toEqual([NO_LABOUR]);
    });
  });

  describe('an action with a required comment', () => {
    const waiting = () =>
      detail({ allowedActions: [{ action: 'waitForParts', commentRequired: true }] });

    it('asks for the comment and sends nothing before it is there', async () => {
      page = await DetailPage.show(waiting());

      await page.click('Wait for parts');
      expect(page.dialog.text).toContain('Wait for parts');

      await page.dialog.click('Wait for parts');
      expect(page.dialog.text).toContain('Enter a comment.');
      expect(openRequests()).toHaveLength(0);
    });

    it('sends the comment and closes the dialog', async () => {
      page = await DetailPage.show(waiting());
      await page.click('Wait for parts');
      await page.dialog.type('Comment', 'Pump ordered');

      page.dialog.button('Wait for parts').click();
      const request = await page.answer(STATUS_URL, detail({ status: 'waitingForParts' }));

      expect(request.request.body).toEqual({
        action: 'waitForParts',
        comment: 'Pump ordered',
        version: 7,
      });
      expect(page.dialog.isOpen).toBe(false);
    });

    it('sends nothing when the dialog is left with Back', async () => {
      page = await DetailPage.show(waiting());
      await page.click('Wait for parts');

      await page.dialog.click('Back');

      expect(page.dialog.isOpen).toBe(false);
      expect(openRequests()).toHaveLength(0);
    });

    it('keeps the typed comment when someone else changed the order, until the user reloads', async () => {
      page = await DetailPage.show(waiting());
      await page.click('Wait for parts');
      await page.dialog.type('Comment', 'Pump ordered');

      page.dialog.button('Wait for parts').click();
      await page.refuse(STATUS_URL, 409, STALE);

      expect(page.dialog.alerts()).toEqual(['Someone else changed this order.']);
      expect(page.dialog.input('Comment').value).toBe('Pump ordered');
      expect(openRequests()).toHaveLength(0);

      page.dialog.button('Reload').click();
      await page.answer(ORDER_URL, detail({ version: 8, allowedActions: [] }));

      expect(page.dialog.isOpen).toBe(false);
      expect(page.actions()).toEqual([]);
    });

    it('keeps the dialog and the comment when Reload fails', async () => {
      page = await DetailPage.show(waiting());
      await page.click('Wait for parts');
      await page.dialog.type('Comment', 'Pump ordered');
      page.dialog.button('Wait for parts').click();
      (await nextRequestTo(STATUS_URL)).error(new ProgressEvent('error'));
      await page.rest();

      page.dialog.button('Reload').click();
      await page.refuse(ORDER_URL, 503);

      expect(page.dialog.isOpen).toBe(true);
      expect(page.dialog.input('Comment').value).toBe('Pump ordered');
      expect(page.dialog.alerts()).toContain(
        "The server still can't be reached. Try Reload again.",
      );
      expect(page.root.querySelector('h1')?.textContent).toBe('Work order WO-000123');

      page.dialog.button('Reload').click();
      await page.answer(ORDER_URL, detail({ version: 8, allowedActions: [] }));
      expect(page.dialog.isOpen).toBe(false);
    });

    it('closes the dialog when the login has ended', async () => {
      page = await DetailPage.show(waiting());
      await page.click('Wait for parts');
      await page.dialog.type('Comment', 'Pump ordered');

      page.dialog.button('Wait for parts').click();
      await page.refuse(STATUS_URL, 401, { code: 'auth.not_logged_in' });
      answerToken();
      await page.rest();

      expect(page.dialog.isOpen).toBe(false);
      expect(TestBed.inject(Router).url).toContain('/login?returnUrl=');
    });

    it('shows a message of the server for the comment next to the field', async () => {
      page = await DetailPage.show(waiting());
      await page.click('Wait for parts');
      await page.dialog.type('Comment', 'Pump ordered');

      page.dialog.button('Wait for parts').click();
      await page.refuse(STATUS_URL, 400, {
        code: 'request.invalid',
        errors: { comment: ['The comment is too long.'] },
      });

      expect(page.dialog.root.querySelector('mat-error')?.textContent).toContain(
        'The comment is too long.',
      );
    });
  });

  describe('Close', () => {
    it('asks first and says what will happen', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('close') }));

      await page.click('Close');

      expect(page.dialog.text).toContain('Are you sure?');
      expect(page.dialog.text).toContain(
        "The order will be closed and can't be changed after that.",
      );
      expect(openRequests()).toHaveLength(0);

      await page.dialog.click('Back');
      expect(openRequests()).toHaveLength(0);
    });

    it('closes the order after the user agrees', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('close') }));
      await page.click('Close');

      page.dialog.button('Close order').click();
      const request = await page.answer(STATUS_URL, detail({ status: 'closed' }));

      expect(request.request.body).toEqual({ action: 'close', comment: null, version: 7 });
      expect(page.dialog.isOpen).toBe(false);
    });
  });

  describe('assigning', () => {
    it('lets a manager pick a technician and sends the choice', async () => {
      page = await DetailPage.show(detail({ technician: null, allowedActions: allowed('assign') }));

      page.button('Assign').click();
      (await nextRequestTo(TECHNICIANS_URL)).flush(staff);
      await page.harness.fixture.whenStable();
      const select = await page.loader.getHarness(MatSelectHarness);
      await select.clickOptions({ text: 'Nora Falk' });

      page.dialog.button('Assign').click();
      const request = await page.answer(ASSIGNEE_URL, detail());

      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({ technicianId: NORA, version: 7 });
      expect(page.dialog.isOpen).toBe(false);
    });

    it('sends nothing before a technician is picked', async () => {
      page = await DetailPage.show(detail({ technician: null, allowedActions: allowed('assign') }));

      page.button('Assign').click();
      (await nextRequestTo(TECHNICIANS_URL)).flush(staff);
      await page.harness.fixture.whenStable();
      await page.dialog.click('Assign');

      expect(page.dialog.text).toContain('Pick a technician.');
      expect(openRequests()).toHaveLength(0);
    });

    it("shows the message of the server in the dialog when the technician can't take the order", async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('reassign') }));

      page.button('Reassign').click();
      (await nextRequestTo(TECHNICIANS_URL)).flush(staff);
      await page.harness.fixture.whenStable();
      const select = await page.loader.getHarness(MatSelectHarness);
      await select.clickOptions({ text: 'Nora Falk' });

      page.dialog.button('Reassign').click();
      await page.refuse(ASSIGNEE_URL, 409, {
        code: 'work_order.technician_not_available',
        detail: 'The order can be assigned only to an active technician.',
      });

      expect(page.dialog.alerts()).toEqual([
        'The order can be assigned only to an active technician.',
      ]);
    });

    it('takes the technician off the order straight away', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('unassign') }));

      page.button('Unassign').click();
      const request = await page.answer(ASSIGNEE_URL, detail({ technician: null }));

      expect(request.request.body).toEqual({ technicianId: null, version: 7 });
      expect(page.section('Order').text).toContain('Not assigned');
    });
  });

  describe('notes', () => {
    it('has no form without the action addNote', async () => {
      page = await DetailPage.show(detail({ allowedActions: [] }));

      expect(page.section('Notes').root.querySelector('form')).toBeNull();
    });

    it('adds a note and empties the field', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('addNote') }));
      const notes = page.section('Notes');
      await notes.type('New note', 'Called the customer.');

      notes.button('Add note').click();
      const order = detail({ allowedActions: allowed('addNote') });
      const request = await page.answer(NOTES_URL, {
        ...order,
        notes: [
          ...order.notes,
          {
            id: 'n2',
            text: 'Called the customer.',
            authorName: 'Mara Lind',
            createdAt: '2026-03-13T08:00:00Z',
          },
        ],
      });

      expect(request.request.body).toEqual({ text: 'Called the customer.' });
      expect(notes.text).toContain('Called the customer.');
      expect(notes.input('New note').value).toBe('');
    });

    it('keeps the text and offers Reload when the server gave no answer, so the note is not added twice', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('addNote') }));
      const notes = page.section('Notes');
      await notes.type('New note', 'Called the customer.');

      notes.button('Add note').click();
      (await nextRequestTo(NOTES_URL)).error(new ProgressEvent('error'));
      await page.harness.fixture.whenStable();

      expect(notes.alerts()).toEqual(['No answer from the server. Reload to see if it was saved.']);
      expect(notes.input('New note').value).toBe('Called the customer.');
      expect(openRequests()).toHaveLength(0);

      notes.button('Reload').click();
      await page.answer(ORDER_URL, detail({ allowedActions: allowed('addNote') }));
      expect(notes.alerts()).toEqual([]);
    });

    it('drops its message after a later change of the order that worked, and keeps the text', async () => {
      const order = () => detail({ allowedActions: allowed('addNote', 'editLines') });
      page = await DetailPage.show(order());
      const notes = page.section('Notes');
      await notes.type('New note', 'Called the customer.');
      notes.button('Add note').click();
      (await nextRequestTo(NOTES_URL)).error(new ProgressEvent('error'));
      await page.rest();
      expect(notes.alerts()).toEqual(['No answer from the server. Reload to see if it was saved.']);

      await sendLabourLine();
      await page.answer(LINES_URL, order());

      expect(notes.alerts()).toEqual([]);
      expect(notes.input('New note').value).toBe('Called the customer.');
    });

    it('shows a message of the server next to the field', async () => {
      page = await DetailPage.show(detail({ allowedActions: allowed('addNote') }));
      const notes = page.section('Notes');
      await notes.type('New note', 'x');

      notes.button('Add note').click();
      await page.refuse(NOTES_URL, 400, {
        code: 'request.invalid',
        errors: { text: ['The note is too long.'] },
      });

      expect(notes.root.querySelector('mat-error')?.textContent).toContain('The note is too long.');
    });
  });

  describe('lines', () => {
    const editable = () => detail({ allowedActions: allowed('editLines') });

    it('has no buttons for the lines without the action editLines', async () => {
      page = await DetailPage.show(detail({ allowedActions: [] }));

      expect(page.section('Labour and parts').root.querySelectorAll('button')).toHaveLength(0);
    });

    it('adds a labour line with the version of the order', async () => {
      page = await DetailPage.show(editable());

      await page.click('Add labour');
      await page.dialog.type('Description', 'Replace the hose');
      await page.dialog.type('Quantity', '0.5');
      await page.dialog.type('Unit price', '60');
      page.dialog.button('Add').click();
      const request = await page.answer(LINES_URL, detail({ version: 8 }));

      expect(request.request.method).toBe('POST');
      expect(request.request.body).toEqual({
        kind: 'labour',
        description: 'Replace the hose',
        quantity: 0.5,
        unitPrice: 60,
        version: 7,
      });
      expect(page.dialog.isOpen).toBe(false);
    });

    it('adds a part line', async () => {
      page = await DetailPage.show(editable());

      await page.click('Add part');
      await page.dialog.type('Description', 'Drain hose');
      await page.dialog.type('Quantity', '1');
      await page.dialog.type('Unit price', '12.5');
      page.dialog.button('Add').click();
      const request = await page.answer(LINES_URL, detail({ version: 8 }));

      expect(request.request.body.kind).toBe('part');
    });

    it('shows the messages of the server next to the fields and keeps what was typed', async () => {
      page = await DetailPage.show(editable());
      await page.click('Add labour');
      await page.dialog.type('Description', 'Replace the hose');
      await page.dialog.type('Quantity', '0');
      await page.dialog.type('Unit price', '60');

      page.dialog.button('Add').click();
      await page.refuse(LINES_URL, 400, {
        code: 'request.invalid',
        errors: { quantity: ['The quantity must be more than 0.'] },
      });

      const errors = Array.from(page.dialog.root.querySelectorAll('mat-error')).map((error) =>
        error.textContent?.trim(),
      );
      expect(errors).toEqual(['The quantity must be more than 0.']);
      expect(page.dialog.input('Description').value).toBe('Replace the hose');
    });

    it('changes a line', async () => {
      page = await DetailPage.show(editable());

      await page.click('Edit');
      expect(page.dialog.input('Description').value).toBe('Clean the drain pump');
      await page.dialog.type('Quantity', '2');
      page.dialog.button('Save').click();
      const request = await page.answer(LINE_URL, detail({ version: 8 }));

      expect(request.request.method).toBe('PUT');
      expect(request.request.body).toEqual({
        description: 'Clean the drain pump',
        quantity: 2,
        unitPrice: 60,
        version: 7,
      });
    });

    it('asks before it removes a line and says which one', async () => {
      page = await DetailPage.show(editable());

      await page.click('Remove');

      expect(page.dialog.text).toContain('Are you sure?');
      expect(page.dialog.text).toContain(
        'The line "Clean the drain pump" will be removed from the order.',
      );
      expect(openRequests()).toHaveLength(0);

      page.dialog.button('Remove line').click();
      const order = detail({ version: 8 });
      const request = await page.answer(LINE_URL, {
        ...order,
        lines: [],
        total: 0,
        labourTotal: 0,
      });

      expect(request.request.method).toBe('DELETE');
      expect(request.request.params.get('version')).toBe('7');
      expect(page.section('Labour and parts').text).toContain('No lines yet.');
    });
  });

  describe('Back to the list', () => {
    it('goes to the plain list when no list was open before', async () => {
      page = await DetailPage.show();

      expect(page.link('Back to the list').getAttribute('href')).toBe('/work-orders');
    });

    it('keeps the filters of the list the user came from', async () => {
      page = await DetailPage.open(manager);
      TestBed.inject(ListAddress).remember('workOrders', { status: 'new', page: '2' });
      await page.answer(ORDER_URL, detail());

      expect(page.link('Back to the list').getAttribute('href')).toBe(
        '/work-orders?status=new&page=2',
      );
    });
  });
});
