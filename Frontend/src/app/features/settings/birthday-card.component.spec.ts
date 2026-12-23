import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideNoopAnimations } from '@angular/platform-browser/animations';
import { MessageService } from '@openng/optimus-ui/api';
import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { BirthdayCardComponent } from './birthday-card.component';
import { daysInMonth } from '../../core/services/birthday.service';

describe('BirthdayCardComponent', () => {
  let http: HttpTestingController;
  let messages: { add: ReturnType<typeof vi.fn> };

  beforeEach(() => {
    messages = { add: vi.fn() };
    TestBed.configureTestingModule({
      imports: [BirthdayCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideNoopAnimations(), { provide: MessageService, useValue: messages }],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function render() {
    const fixture = TestBed.createComponent(BirthdayCardComponent);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  it('saves a day and month only when both are set and changed', () => {
    const card = render();
    http.expectOne('/api/v1/applicationuser/me/birthday').flush({ day: null, month: null });
    expect(card.canSave()).toBe(false);

    card.setMonth(3);
    expect(card.canSave()).toBe(false);
    card.day.set(12);
    expect(card.canSave()).toBe(true);

    card.save();
    const req = http.expectOne(r => r.method === 'PUT');
    expect(req.request.body).toEqual({ day: 12, month: 3 });
    req.flush({ day: 12, month: 3 });
    expect(card.canSave()).toBe(false);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'success' }));
  });

  it('keeps the day within the month', () => {
    const card = render();
    http.expectOne('/api/v1/applicationuser/me/birthday').flush({ day: 31, month: 1 });
    card.setMonth(2);
    expect(card.day()).toBe(29);
    expect(card.dayOptions().length).toBe(30);
    expect(daysInMonth(4)).toBe(30);
  });

  it('clears it with both empty', () => {
    const card = render();
    http.expectOne('/api/v1/applicationuser/me/birthday').flush({ day: 5, month: 6 });
    card.day.set(null);
    card.setMonth(null);
    card.save();
    http.expectOne(r => r.method === 'PUT' && r.body.day === null && r.body.month === null).flush({ day: null, month: null });
  });
});
