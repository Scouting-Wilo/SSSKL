import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { vi } from 'vitest';
import {
  CHRISTMAS_CLASS,
  FESTIVE_RECHECK_MS,
  FESTIVE_STORAGE_KEY,
  FestiveService,
  isChristmasSeason,
  parseChristmasThemeMode,
} from './festive.service';

describe('isChristmasSeason', () => {
  it.each([
    [new Date(2026, 11, 5), false],
    [new Date(2026, 11, 6), true],
    [new Date(2026, 11, 25), true],
    [new Date(2027, 0, 1), true],
    [new Date(2027, 0, 6, 23, 59), true],
    [new Date(2027, 0, 7), false],
    [new Date(2026, 6, 15), false],
  ])('%s → %s', (date, expected) => {
    expect(isChristmasSeason(date)).toBe(expected);
  });
});

describe('parseChristmasThemeMode', () => {
  it('reads on and off, in any casing, and treats anything else as auto', () => {
    expect(parseChristmasThemeMode('on')).toBe('on');
    expect(parseChristmasThemeMode(' OFF ')).toBe('off');
    expect(parseChristmasThemeMode('auto')).toBe('auto');
    expect(parseChristmasThemeMode('')).toBe('auto');
    expect(parseChristmasThemeMode(null)).toBe('auto');
    expect(parseChristmasThemeMode('kerst')).toBe('auto');
  });
});

describe('FestiveService', () => {
  let http: HttpTestingController;

  function create(): FestiveService {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    return TestBed.inject(FestiveService);
  }

  beforeEach(() => localStorage.clear());

  afterEach(() => {
    vi.useRealTimers();
    localStorage.clear();
    document.documentElement.classList.remove(CHRISTMAS_CLASS);
  });

  it('is on in the season by default and puts the class on <html>', () => {
    const service = create();
    service.today.set(new Date(2026, 11, 18));
    TestBed.tick();
    expect(service.christmas()).toBe(true);
    expect(document.documentElement.classList.contains(CHRISTMAS_CLASS)).toBe(true);

    service.today.set(new Date(2026, 10, 18));
    TestBed.tick();
    expect(service.christmas()).toBe(false);
    expect(document.documentElement.classList.contains(CHRISTMAS_CLASS)).toBe(false);
  });

  it('follows the admins: on all year, or off in the season', () => {
    const service = create();
    service.today.set(new Date(2026, 6, 1));
    service.mode.set('on');
    expect(service.christmas()).toBe(true);

    service.today.set(new Date(2026, 11, 24));
    service.mode.set('off');
    expect(service.seasonActive()).toBe(false);
    expect(service.christmas()).toBe(false);
  });

  it('remembers a member turning it off on this device', () => {
    const service = create();
    service.mode.set('on');
    service.setEnabled(false);
    expect(localStorage.getItem(FESTIVE_STORAGE_KEY)).toBe('off');
    expect(service.seasonActive()).toBe(true);
    expect(service.christmas()).toBe(false);

    service.setEnabled(true);
    expect(localStorage.getItem(FESTIVE_STORAGE_KEY)).toBeNull();
    expect(service.christmas()).toBe(true);
  });

  it('starts off when the member turned it off before (the mobile app writes the same key)', () => {
    localStorage.setItem(FESTIVE_STORAGE_KEY, 'off');
    expect(create().enabled()).toBe(false);
  });

  it('loads the setting once on start and again every hour', () => {
    vi.useFakeTimers();
    const service = create();
    service.start();
    service.start();
    http.expectOne('/api/v1/GlobalSettings/ChristmasTheme').flush({ key: 'ChristmasTheme', value: 'on' });
    expect(service.mode()).toBe('on');

    vi.advanceTimersByTime(FESTIVE_RECHECK_MS);
    http.expectOne('/api/v1/GlobalSettings/ChristmasTheme').flush(null, { status: 204, statusText: 'No Content' });
    expect(service.mode()).toBe('auto');
    http.verify();
  });

  it('keeps what it had when the setting fails to load', () => {
    const service = create();
    service.mode.set('off');
    service.start();
    http.expectOne('/api/v1/GlobalSettings/ChristmasTheme').flush('boom', { status: 500, statusText: 'Server Error' });
    expect(service.mode()).toBe('off');
  });
});
