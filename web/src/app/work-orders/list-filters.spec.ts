import { convertToParamMap, Params } from '@angular/router';
import { countActive, defaults, fromParams, isDay, ListFilters, toParams } from './list-filters';

const TECHNICIAN = '0b6f4c1e-2a3d-4e5f-8a9b-0c1d2e3f4a5b';
const CUSTOMER = '7d1e2f3a-4b5c-4d6e-9f8a-1b2c3d4e5f6a';

const read = (params: Params) => fromParams(convertToParamMap(params));

describe('list filters', () => {
  describe('from the address', () => {
    it('gives the defaults for an address without parameters', () => {
      expect(read({})).toEqual(defaults);
      expect(defaults).toEqual({
        status: [],
        priority: null,
        technicianId: null,
        customerId: null,
        overdue: false,
        createdFrom: '',
        createdTo: '',
        completedFrom: '',
        completedTo: '',
        dueFrom: '',
        dueTo: '',
        search: '',
        sort: 'number',
        direction: 'desc',
        page: 1,
        pageSize: 25,
      });
    });

    it('reads every filter', () => {
      const filters = read({
        status: ['new', 'waitingForParts'],
        priority: 'urgent',
        technicianId: TECHNICIAN,
        customerId: CUSTOMER,
        overdue: 'true',
        createdFrom: '2026-03-01',
        createdTo: '2026-03-31',
        completedFrom: '2026-04-01',
        completedTo: '2026-04-30',
        dueFrom: '2026-05-04',
        dueTo: '2026-05-10',
        search: 'washing machine',
        sort: 'dueDate',
        direction: 'asc',
        page: '3',
        pageSize: '50',
      });

      expect(filters).toEqual({
        status: ['new', 'waitingForParts'],
        priority: 'urgent',
        technicianId: TECHNICIAN,
        customerId: CUSTOMER,
        overdue: true,
        createdFrom: '2026-03-01',
        createdTo: '2026-03-31',
        completedFrom: '2026-04-01',
        completedTo: '2026-04-30',
        dueFrom: '2026-05-04',
        dueTo: '2026-05-10',
        search: 'washing machine',
        sort: 'dueDate',
        direction: 'asc',
        page: 3,
        pageSize: 50,
      });
    });

    it('reads one status as a list', () => {
      expect(read({ status: 'closed' }).status).toEqual(['closed']);
    });

    it('keeps each status once, in the order of the workflow', () => {
      expect(read({ status: ['closed', 'new', 'closed'] }).status).toEqual(['new', 'closed']);
    });

    it.each([
      ['an unknown status', { status: ['new', 'lost'] }, { status: ['new'] }],
      ['a status in another case', { status: 'NEW' }, { status: [] }],
      ['an unknown priority', { priority: 'highest' }, { priority: null }],
      ['a technician that is not an id', { technicianId: '12' }, { technicianId: null }],
      ['a customer that is not an id', { customerId: 'x' }, { customerId: null }],
      ['an overdue that is not true', { overdue: 'yes' }, { overdue: false }],
      ['a date in another format', { createdFrom: '01.03.2026' }, { createdFrom: '' }],
      ['a day that does not exist', { createdTo: '2026-02-30' }, { createdTo: '' }],
      ['a year before 2000', { completedFrom: '1999-12-31' }, { completedFrom: '' }],
      ['a year after 2100', { completedTo: '2101-01-01' }, { completedTo: '' }],
      ['a due date in another format', { dueFrom: '04.05.2026' }, { dueFrom: '' }],
      ['a due date that does not exist', { dueTo: '2026-02-30' }, { dueTo: '' }],
      ['an unknown sort', { sort: 'title' }, { sort: 'number' }],
      ['an unknown direction', { direction: 'up' }, { direction: 'desc' }],
      ['page zero', { page: '0' }, { page: 1 }],
      ['a negative page', { page: '-2' }, { page: 1 }],
      ['a page that is not a whole number', { page: '2.5' }, { page: 1 }],
      ['a page after the last one the server accepts', { page: '10001' }, { page: 1 }],
      ['a page size that is not offered', { pageSize: '37' }, { pageSize: 25 }],
      ['a parameter that is given twice', { priority: ['low', 'high'] }, { priority: 'low' }],
    ])('drops %s', (_, params, expected) => {
      expect(read(params)).toEqual({ ...defaults, ...expected });
    });

    it('cuts the spaces around the search and the text after 100 characters', () => {
      expect(read({ search: '  pump  ' }).search).toBe('pump');
      expect(read({ search: 'a'.repeat(120) }).search).toBe('a'.repeat(100));
    });

    it('ignores parameters it does not know', () => {
      expect(read({ debug: '1' })).toEqual(defaults);
    });
  });

  describe('to the address', () => {
    it('leaves the defaults out', () => {
      expect(toParams(defaults)).toEqual({});
    });

    it('writes every filter that is set', () => {
      const filters: ListFilters = {
        status: ['new', 'waitingForParts'],
        priority: 'urgent',
        technicianId: TECHNICIAN,
        customerId: CUSTOMER,
        overdue: true,
        createdFrom: '2026-03-01',
        createdTo: '2026-03-31',
        completedFrom: '2026-04-01',
        completedTo: '2026-04-30',
        dueFrom: '2026-05-04',
        dueTo: '2026-05-10',
        search: 'washing machine',
        sort: 'dueDate',
        direction: 'asc',
        page: 3,
        pageSize: 50,
      };

      expect(toParams(filters)).toEqual({
        status: ['new', 'waitingForParts'],
        priority: 'urgent',
        technicianId: TECHNICIAN,
        customerId: CUSTOMER,
        overdue: 'true',
        createdFrom: '2026-03-01',
        createdTo: '2026-03-31',
        completedFrom: '2026-04-01',
        completedTo: '2026-04-30',
        dueFrom: '2026-05-04',
        dueTo: '2026-05-10',
        search: 'washing machine',
        sort: 'dueDate',
        direction: 'asc',
        page: '3',
        pageSize: '50',
      });
      expect(read(toParams(filters))).toEqual(filters);
    });

    it('writes only what differs from the defaults', () => {
      expect(toParams({ ...defaults, direction: 'asc', page: 2 })).toEqual({
        direction: 'asc',
        page: '2',
      });
    });
  });

  describe('counting', () => {
    it('finds no active filter in the defaults, whatever the sort and the page are', () => {
      expect(countActive({ ...defaults, sort: 'priority', direction: 'asc', page: 4 })).toBe(0);
    });

    it('counts each filter once, also with several statuses', () => {
      const filters: ListFilters = {
        ...defaults,
        status: ['new', 'closed'],
        overdue: true,
        search: 'pump',
      };

      expect(countActive(filters)).toBe(3);
    });
  });

  describe('a day', () => {
    it.each(['2000-01-01', '2026-02-28', '2028-02-29', '2100-12-31'])('accepts %s', (text) => {
      expect(isDay(text)).toBe(true);
    });

    it.each(['', '2026-2-3', '0202-03-29', '2026-13-01', '2027-02-29', '2026-03-29T10:00'])(
      'refuses "%s"',
      (text) => {
        expect(isDay(text)).toBe(false);
      },
    );
  });
});
