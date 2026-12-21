import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { EventService } from './event.service';
import { EventDto, PaginationObject } from '../../../core/models/event.model';

describe('EventService', () => {
  let service: EventService;
  let httpMock: HttpTestingController;

  const mockResponse: PaginationObject<EventDto> = {
    items: [{ 
      id: '1', 
      title: 'Test Event', 
      description: 'Test', 
      creatorId: '1', 
      creatorName: 'Test', 
      createdOn: new Date().toISOString(), 
      startDateTime: new Date().toISOString(), 
      endDateTime: new Date().toISOString(), 
      acceptedUsers: [], 
      declinedUsers: [], 
      requiredRoles: [] 
    }],
    totalCount: 1
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        EventService,
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    });
    service = TestBed.inject(EventService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('should fetch events', () => {
    service.getEvents().subscribe((res) => {
      expect(res.items.length).toBe(1);
      expect(res.items[0].title).toBe('Test Event');
    });

    const req = httpMock.expectOne((req) => req.url === '/api/v1/Events');
    expect(req.request.method).toBe('GET');
    req.flush(mockResponse);
  });

  it('sends answers and the bring list calls to their endpoints', () => {
    service.answer('e1', 'maybe', 'Later').subscribe();
    service.getBringList('e1').subscribe();
    service.addBringItem('e1', 'Chips').subscribe();
    service.deleteBringItem('e1', 'i1').subscribe();
    service.claimBringItem('e1', 'i1', true).subscribe();
    service.claimBringItem('e1', 'i1', false).subscribe();

    const answer = httpMock.expectOne('/api/v1/Events/e1/answer');
    expect(answer.request.method).toBe('PUT');
    expect(answer.request.body).toEqual({ answer: 'maybe', note: 'Later' });
    answer.flush(null);
    httpMock.expectOne((r) => r.method === 'GET' && r.url === '/api/v1/Events/e1/bringlist').flush({ items: [], canManage: false });
    const add = httpMock.expectOne((r) => r.method === 'POST' && r.url === '/api/v1/Events/e1/bringlist');
    expect(add.request.body).toEqual({ name: 'Chips' });
    add.flush(null);
    httpMock.expectOne((r) => r.method === 'DELETE' && r.url === '/api/v1/Events/e1/bringlist/i1').flush(null);
    httpMock.expectOne((r) => r.method === 'POST' && r.url === '/api/v1/Events/e1/bringlist/i1/claim').flush(null);
    httpMock.expectOne((r) => r.method === 'DELETE' && r.url === '/api/v1/Events/e1/bringlist/i1/claim').flush(null);
  });
});
