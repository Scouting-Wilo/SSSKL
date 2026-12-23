import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

/** An invite link: accounts registered with it get the User role without waiting for approval. */
export interface InviteLinkDto {
  id: string;
  code: string;
  note: string | null;
  createdOn: string;
  expiresOn: string;
  maxUses: number | null;
  useCount: number;
  revokedOn: string | null;
  createdByName: string;
  isActive: boolean;
}

export interface InviteLinkCreateDto {
  validDays: number;
  maxUses: number | null;
  note: string | null;
}

export interface InviteLinkCheckDto {
  valid: boolean;
  expiresOn: string | null;
}

/** The registration page's link for an invite code. */
export function inviteUrl(origin: string, code: string): string {
  return `${origin.replace(/\/$/, '')}/register?invite=${encodeURIComponent(code)}`;
}

@Injectable({ providedIn: 'root' })
export class InviteLinkService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = '/api/v1/invitelink';

  getAll(): Observable<InviteLinkDto[]> {
    return this.http.get<InviteLinkDto[]>(this.apiUrl);
  }

  create(dto: InviteLinkCreateDto): Observable<InviteLinkDto> {
    return this.http.post<InviteLinkDto>(this.apiUrl, dto);
  }

  revoke(id: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }

  /** Anonymous: whether the link still works, for the registration page. */
  check(code: string): Observable<InviteLinkCheckDto> {
    return this.http.get<InviteLinkCheckDto>(`${this.apiUrl}/check/${encodeURIComponent(code)}`);
  }
}
