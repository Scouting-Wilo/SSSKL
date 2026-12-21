export interface ApplicationUserDto {
  id: string;
  userName: string;
  fullName: string;
  saldo: number;
  lastOrdered?: string;
  /** Only filled in the admin user list (GET applicationuser/admin); the member list leaves it out. */
  roles: string[];
  profilePictureUrl?: string;
  description?: string;
  /** Only in the admin user list: the account waits for approval (Guest without a member role). */
  membershipPending?: boolean | null;
  /** Only in the admin user list: when the account was archived (anonymised). */
  archivedOn?: string | null;
}

export interface ApplicationUserDetailedDto {
  id: string;
  userName: string;
  email?: string;
  emailConfirmed: boolean;
  phoneNumber?: string;
  phoneNumberConfirmed: boolean;
  name?: string;
  surname?: string;
  fullName: string;
  saldo: number;
  lastOrdered?: string;
  profilePictureUrl?: string;
  roles: string[];
  description?: string;
  /** Only from GET /me: an admin who must set up 2FA or a passkey before admin pages work. */
  secondFactorRequired?: boolean | null;
  /** A self-registered account that an admin hasn't approved yet: only settings and about work. */
  membershipPending?: boolean;
  /** A review account (Reviewer role only): can look around but not order or change anything. */
  readOnly?: boolean;
  archivedOn?: string | null;
  /** Only on /me: "Ontdek SSSKL" hasn't been seen since it was last reset. */
  featureTourPending?: boolean | null;
  /** Only on /me: the features admins switched off (see core/services/feature-switches.ts). */
  disabledFeatures?: string[] | null;
}

export interface ApplicationUserUpdateDto {
  id?: string;
  userName?: string;
  email?: string;
  emailConfirmed: boolean;
  phoneNumber?: string;
  phoneNumberConfirmed: boolean;
  name?: string;
  surname?: string;
  password?: string;
  roles?: string[];
  description?: string;
}

export interface PaginatedUsers {
  items: ApplicationUserDto[];
  totalCount: number;
}

export interface ApplicationUserSelfUpdateDto {
  phoneNumber?: string;
  name?: string;
  surname?: string;
  description?: string;
}
