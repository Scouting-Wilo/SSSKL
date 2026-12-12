import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Subject, tap } from 'rxjs';

/** Problem codes the API answers with 403 for accounts that wait for approval or are read-only. */
export const MEMBERSHIP_PROBLEM_CODES = ['membership_pending', 'reviewer_read_only'] as const;
export type MembershipProblemCode = (typeof MEMBERSHIP_PROBLEM_CODES)[number];

export interface MembershipProblem {
  code: MembershipProblemCode;
  detail: string;
}

/** Passes the API's membership refusals to the layout, which shows them as a toast. */
@Injectable({ providedIn: 'root' })
export class MembershipProblemService {
  private readonly problemsSubject = new Subject<MembershipProblem>();
  readonly problems$ = this.problemsSubject.asObservable();
  private lastShown = new Map<string, number>();

  report(problem: MembershipProblem, now = Date.now()): void {
    // Several requests on one page fail together: one toast is enough.
    const last = this.lastShown.get(problem.code);
    if (last !== undefined && now - last < 5000) return;
    this.lastShown.set(problem.code, now);
    this.problemsSubject.next(problem);
  }
}

export function readMembershipProblem(error: unknown): MembershipProblem | null {
  if (!(error instanceof HttpErrorResponse) || error.status !== 403) return null;
  const body = error.error as { code?: unknown; detail?: unknown } | null;
  const code = body && typeof body === 'object' ? body.code : undefined;
  if (typeof code !== 'string' || !(MEMBERSHIP_PROBLEM_CODES as readonly string[]).includes(code)) return null;
  return {
    code: code as MembershipProblemCode,
    detail: typeof body?.detail === 'string' ? body.detail : '',
  };
}

/** Reports 403 membership_pending / reviewer_read_only; the error still reaches the caller. */
export const membershipProblemInterceptor: HttpInterceptorFn = (req, next) => {
  const problems = inject(MembershipProblemService);
  return next(req).pipe(
    tap({
      error: (error: unknown) => {
        const problem = readMembershipProblem(error);
        if (problem) problems.report(problem);
      },
    }),
  );
};
