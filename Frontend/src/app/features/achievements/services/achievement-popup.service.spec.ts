import { TestBed } from '@angular/core/testing';
import { AchievementPopupService } from './achievement-popup.service';
import { AchievementService } from './achievement.service';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { signal } from '@angular/core';
import { AuthService } from '../../../core/auth/auth.service';

describe('AchievementPopupService', () => {
  let service: AchievementPopupService;
  let achievementServiceMock: any;
  const currentUser = signal<{ disabledFeatures?: string[] } | null>(null);

  beforeEach(() => {
    currentUser.set(null);
    achievementServiceMock = {
      getUnseenAchievementEntries: vi.fn().mockReturnValue(of([]))
    };

    TestBed.configureTestingModule({
      providers: [
        AchievementPopupService,
        { provide: AchievementService, useValue: achievementServiceMock },
        { provide: AuthService, useValue: { currentUser } }
      ]
    });
    service = TestBed.inject(AchievementPopupService);
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('should initialize with null unseenEntries', () => {
    expect(service.unseenEntries()).toBeNull();
  });

  it('should set unseenEntries when checkUnseenAchievements finds entries', () => {
    const mockEntries = [{ id: '1', achievementName: 'Test' }] as any;
    achievementServiceMock.getUnseenAchievementEntries.mockReturnValue(of(mockEntries));
    
    service.checkUnseenAchievements();
    expect(service.unseenEntries()).toEqual(mockEntries);
  });

  it('does not ask for new achievements while they are switched off', () => {
    currentUser.set({ disabledFeatures: ['achievements'] });

    service.checkUnseenAchievements();

    expect(achievementServiceMock.getUnseenAchievementEntries).not.toHaveBeenCalled();
  });

  it('should clear unseenEntries', () => {
    service.unseenEntries.set([{ id: '1' }] as any);
    service.clear();
    expect(service.unseenEntries()).toBeNull();
  });
});
