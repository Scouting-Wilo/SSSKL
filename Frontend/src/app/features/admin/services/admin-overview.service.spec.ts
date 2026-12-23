import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { AdminOverviewService } from './admin-overview.service';

describe('AdminOverviewService', () => {
  let service: AdminOverviewService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(AdminOverviewService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('keeps the to-do counts and asks again at most once a minute unless forced', () => {
    service.refreshTodo().subscribe();
    http.expectOne('/api/v1/admin/todo').flush({ total: 3 });
    expect(service.todo()?.total).toBe(3);

    service.refreshTodo().subscribe();
    http.expectNone('/api/v1/admin/todo');

    service.refreshTodo(true).subscribe();
    http.expectOne('/api/v1/admin/todo').flush({ total: 1 });
    expect(service.todo()?.total).toBe(1);
  });

  it('shows no counts when the API refuses (an admin without a second factor)', () => {
    service.todo.set({ total: 2 } as never);
    let result: unknown = 'unset';
    service.refreshTodo(true).subscribe((todo) => (result = todo));
    http.expectOne('/api/v1/admin/todo').flush({}, { status: 403, statusText: 'Forbidden' });
    expect(result).toBeNull();
    expect(service.todo()).toBeNull();
  });

  it('asks for the treasury over a number of months', () => {
    service.getTreasury(6).subscribe();
    http.expectOne('/api/v1/admin/treasury?months=6').flush({ months: [], debtors: [] });
  });
});
