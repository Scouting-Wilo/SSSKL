import { HttpErrorResponse } from '@angular/common/http';
import { MembershipProblemService, readMembershipProblem } from './membership-problem.interceptor';

describe('readMembershipProblem', () => {
  it('reads the code and the Dutch detail of a 403', () => {
    const error = new HttpErrorResponse({
      status: 403,
      error: { code: 'membership_pending', detail: 'Je account wacht op goedkeuring door een beheerder.' },
    });
    expect(readMembershipProblem(error)).toEqual({
      code: 'membership_pending',
      detail: 'Je account wacht op goedkeuring door een beheerder.',
    });
  });

  it('ignores other 403s and other statuses', () => {
    expect(readMembershipProblem(new HttpErrorResponse({ status: 403, error: { code: 'admin_second_factor_required' } }))).toBeNull();
    expect(readMembershipProblem(new HttpErrorResponse({ status: 409, error: { code: 'reviewer_read_only' } }))).toBeNull();
    expect(readMembershipProblem(new Error('x'))).toBeNull();
  });
});

describe('MembershipProblemService', () => {
  it('reports a code once while several requests fail together', () => {
    const service = new MembershipProblemService();
    const seen: string[] = [];
    service.problems$.subscribe((p) => seen.push(p.code));

    service.report({ code: 'reviewer_read_only', detail: 'a' }, 1000);
    service.report({ code: 'reviewer_read_only', detail: 'a' }, 2000);
    service.report({ code: 'membership_pending', detail: 'b' }, 2000);
    service.report({ code: 'reviewer_read_only', detail: 'a' }, 7000);

    expect(seen).toEqual(['reviewer_read_only', 'membership_pending', 'reviewer_read_only']);
  });
});
