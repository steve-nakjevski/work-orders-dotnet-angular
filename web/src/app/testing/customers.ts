import { Paged } from '../core/paged.model';
import { Customer } from '../customers/customer.model';
import { bakery } from './work-order-list';

export const HOTEL = '9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d';

export const hotel: Customer = {
  id: HOTEL,
  name: 'Hotel Lindenhof',
  phone: '030 555 02 02',
  email: 'service@hotel-lindenhof.example.com',
  address: 'Lindenweg 4, Berlin',
  isArchived: false,
};

export const customers = (
  items: Customer[] = [bakery, hotel],
  changes: Partial<Paged<Customer>> = {},
): Paged<Customer> => ({ items, page: 1, pageSize: 25, total: items.length, ...changes });
