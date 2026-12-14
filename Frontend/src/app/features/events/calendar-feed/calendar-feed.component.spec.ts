import { TestBed } from '@angular/core/testing';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { of, throwError } from 'rxjs';
import { MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import { CalendarFeedComponent } from './calendar-feed.component';
import { EventService } from '../services/event.service';
import { UrlService } from '../../../core/services/url.service';

describe('CalendarFeedComponent', () => {
  let eventService: { getCalendarFeed: ReturnType<typeof vi.fn>; resetCalendarFeed: ReturnType<typeof vi.fn> };
  let messages: { add: ReturnType<typeof vi.fn> };
  let resolve: (u: string) => string;

  function create(autoOpen = false) {
    TestBed.configureTestingModule({
      imports: [CalendarFeedComponent, NoopAnimationsModule],
      providers: [
        { provide: EventService, useValue: eventService },
        { provide: MessageService, useValue: messages },
        { provide: UrlService, useValue: { resolveApiUrl: (u: string) => resolve(u) } },
      ],
    });
    const fixture = TestBed.createComponent(CalendarFeedComponent);
    fixture.componentRef.setInput('autoOpen', autoOpen);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    eventService = {
      getCalendarFeed: vi.fn(() => of({ path: '/api/v1/events/calendar/abc.ics' })),
      resetCalendarFeed: vi.fn(() => of({ path: '/api/v1/events/calendar/def.ics' })),
    };
    messages = { add: vi.fn() };
    resolve = (u) => `https://api.example${u}`;
  });

  it('loads the feed once and shows it with a webcal link', () => {
    const fixture = create();
    const c = fixture.componentInstance;

    c.open();
    c.open();
    fixture.detectChanges();

    expect(eventService.getCalendarFeed).toHaveBeenCalledTimes(1);
    expect(c.feedUrl()).toBe('https://api.example/api/v1/events/calendar/abc.ics');
    expect(c.webcalUrl()).toBe('webcal://api.example/api/v1/events/calendar/abc.ics');
    expect(document.querySelector<HTMLInputElement>('#calendarFeedUrl')?.value).toBe(c.feedUrl());
    expect(document.querySelector('a[href^="webcal://"]')).not.toBeNull();
  });

  it('opens straight away with autoOpen (the onboarding checklist link)', () => {
    const c = create(true).componentInstance;

    expect(c.visible()).toBe(true);
    expect(eventService.getCalendarFeed).toHaveBeenCalledTimes(1);
  });

  it('stays closed without autoOpen', () => {
    const c = create().componentInstance;

    expect(c.visible()).toBe(false);
    expect(eventService.getCalendarFeed).not.toHaveBeenCalled();
  });

  it('uses the page origin when the API is on the same origin', () => {
    resolve = (u) => u;
    const c = create().componentInstance;

    c.open();

    expect(c.feedUrl()).toBe(`${window.location.origin}/api/v1/events/calendar/abc.ics`);
  });

  it('replaces the link', () => {
    const c = create().componentInstance;
    c.open();

    c.reset();

    expect(c.feedUrl()).toContain('def.ics');
    expect(c.resetting()).toBe(false);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'success' }));
  });

  it('reports failures', () => {
    eventService.getCalendarFeed.mockReturnValue(throwError(() => new Error('x')));
    eventService.resetCalendarFeed.mockReturnValue(throwError(() => new Error('x')));
    const c = create().componentInstance;

    c.open();
    expect(c.error()).toBe(true);

    c.reset();
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error' }));
  });

  it('copies the link', async () => {
    const writeText = vi.fn(() => Promise.resolve());
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    const c = create().componentInstance;

    c.copy('https://x');
    await Promise.resolve();
    await Promise.resolve();

    expect(writeText).toHaveBeenCalledWith('https://x');
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: 'Link gekopieerd naar klembord' }));
  });
});
