import { convertToParamMap, Params } from '@angular/router';
import { defaults, fromParams, toParams } from './customer-filters';

const read = (params: Params) => fromParams(convertToParamMap(params));

describe('customer filters', () => {
  it('gives the defaults for an address without parameters', () => {
    expect(read({})).toEqual(defaults);
    expect(defaults).toEqual({ search: '', includeArchived: false, page: 1, pageSize: 25 });
  });

  it('reads the search, the archived choice and the page', () => {
    expect(
      read({ search: ' bakery ', includeArchived: 'true', page: '3', pageSize: '50' }),
    ).toEqual({ search: 'bakery', includeArchived: true, page: 3, pageSize: 50 });
  });

  it('drops values the API would refuse', () => {
    const filters = read({
      search: 'x'.repeat(150),
      includeArchived: 'yes',
      page: '0',
      pageSize: '7',
    });

    expect(filters).toEqual({ ...defaults, search: 'x'.repeat(100) });
  });

  it('leaves the defaults out of the address', () => {
    expect(toParams(defaults)).toEqual({});
  });

  it('writes what differs from the defaults', () => {
    expect(toParams({ search: 'bakery', includeArchived: true, page: 2, pageSize: 10 })).toEqual({
      search: 'bakery',
      includeArchived: 'true',
      page: '2',
      pageSize: '10',
    });
  });
});
