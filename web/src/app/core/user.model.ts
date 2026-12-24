export type Role = 'manager' | 'technician';

export interface CurrentUser {
  id: string;
  displayName: string;
  role: Role;
}
