export interface Customer {
  id: string;
  name: string;
  phone: string;
  email: string | null;
  address: string | null;
  isArchived: boolean;
}

/** What a form sends for a new customer and for an edit. */
export type CustomerValues = Pick<Customer, 'name' | 'phone' | 'email' | 'address'>;
