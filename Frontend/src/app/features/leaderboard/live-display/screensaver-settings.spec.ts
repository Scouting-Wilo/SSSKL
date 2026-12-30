import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ScreensaverSettings, loadScreensaverSettings, settingIsOn } from './screensaver-settings';

describe('settingIsOn', () => {
  it('is only off for a stored false', () => {
    expect(settingIsOn('false')).toBe(false);
    expect(settingIsOn(' FALSE ')).toBe(false);
    expect(settingIsOn('true')).toBe(true);
    expect(settingIsOn('')).toBe(true);
    expect(settingIsOn(null)).toBe(true);
    expect(settingIsOn(undefined)).toBe(true);
  });
});

describe('loadScreensaverSettings', () => {
  let http: HttpTestingController;
  let result: ScreensaverSettings | undefined;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    result = undefined;
    loadScreensaverSettings(TestBed.inject(HttpClient)).subscribe((s) => (result = s));
  });

  afterEach(() => http.verify());

  it('reads both switches', () => {
    http.expectOne('/api/v1/GlobalSettings/KioskScreensaverLiveDisplay').flush({ key: 'KioskScreensaverLiveDisplay', value: 'false' });
    http.expectOne('/api/v1/GlobalSettings/KioskScreensaverBouncingLogo').flush({ key: 'KioskScreensaverBouncingLogo', value: 'true' });

    expect(result).toEqual({ liveDisplay: false, bouncingLogo: true });
  });

  it('counts a switch that was never saved or cannot be read as on', () => {
    http.expectOne('/api/v1/GlobalSettings/KioskScreensaverLiveDisplay').flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne('/api/v1/GlobalSettings/KioskScreensaverBouncingLogo').flush('boom', { status: 500, statusText: 'Server Error' });

    expect(result).toEqual({ liveDisplay: true, bouncingLogo: true });
  });
});
