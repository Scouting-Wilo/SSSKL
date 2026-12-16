import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { LiveDisplayMemeService } from './live-display-meme.service';

describe('LiveDisplayMemeService', () => {
  let service: LiveDisplayMemeService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(LiveDisplayMemeService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('lists the memes', () => {
    let result: unknown;
    service.getAll().subscribe((memes) => (result = memes));

    const req = httpMock.expectOne('/api/v1/livedisplaymeme');
    expect(req.request.method).toBe('GET');
    req.flush([{ id: 'a', imageUrl: '/api/v1/blob/meme/image/a', createdOn: '' }]);
    expect(result).toEqual([{ id: 'a', imageUrl: '/api/v1/blob/meme/image/a', createdOn: '' }]);
  });

  it('uploads a meme as base64 JSON', async () => {
    const done = new Promise<void>((resolve) => {
      service.add(new File(['hi'], 'grap.png', { type: 'image/png' })).subscribe(() => resolve());
    });
    await vi.waitFor(() => httpMock.expectOne('/api/v1/livedisplaymeme'), { timeout: 1000 }).then((req) => {
      expect(req.request.method).toBe('POST');
      expect(req.request.body).toEqual({ fileName: 'grap.png', contentType: 'image/png', base64Content: btoa('hi') });
      req.flush({ id: 'a', imageUrl: '/x', createdOn: '' });
    });
    await done;
  });

  it('deletes a meme', () => {
    service.delete('a').subscribe();
    const req = httpMock.expectOne('/api/v1/livedisplaymeme/a');
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });
});
