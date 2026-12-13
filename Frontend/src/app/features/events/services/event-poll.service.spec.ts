import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { EventPollService } from './event-poll.service';

describe('EventPollService', () => {
  let service: EventPollService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(EventPollService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('pages the polls', () => {
    service.getPolls(0, 20).subscribe();
    const req = http.expectOne((r) => r.url === '/api/v1/EventPolls');
    expect(req.request.params.get('skip')).toBe('0');
    expect(req.request.params.get('take')).toBe('20');
    req.flush({ items: [], totalCount: 0 });
  });

  it('answers one date', () => {
    service.answer('p1', 'o1', 'Maybe').subscribe();
    const req = http.expectOne('/api/v1/EventPolls/p1/options/o1/answer');
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ answer: 'Maybe' });
    req.flush({});
  });

  it('closes on a date', () => {
    service.close('p1', 'o2').subscribe();
    const req = http.expectOne('/api/v1/EventPolls/p1/close');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ optionId: 'o2' });
    req.flush({});
  });

  it('creates, updates and deletes', () => {
    const save = { title: 'Kerstdiner', requiredRoles: [], options: [] };
    service.createPoll(save).subscribe();
    http.expectOne((r) => r.method === 'POST' && r.url === '/api/v1/EventPolls').flush({});
    service.updatePoll('p1', save).subscribe();
    http.expectOne((r) => r.method === 'PUT' && r.url === '/api/v1/EventPolls/p1').flush({});
    service.deletePoll('p1').subscribe();
    http.expectOne((r) => r.method === 'DELETE' && r.url === '/api/v1/EventPolls/p1').flush(null);
  });
});
