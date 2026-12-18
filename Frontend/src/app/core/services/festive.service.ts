import { DestroyRef, DOCUMENT, Injectable, Injector, computed, effect, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';

/**
 * The admins' choice for the Christmas look (global setting `ChristmasTheme`): `auto` (the default) shows it
 * from 6 December (after Sinterklaas) to 6 January (Driekoningen), `on` always, `off` never.
 */
export type ChristmasThemeMode = 'auto' | 'on' | 'off';

export const CHRISTMAS_THEME_SETTING = 'ChristmasTheme';

/** Where the personal choice is kept on this device: 'off' turns the Christmas look off. The mobile app writes it too. */
export const FESTIVE_STORAGE_KEY = 'sssklv2-festive';

/** The class on <html> while the Christmas look is on; styles.css and the festive components key off it. */
export const CHRISTMAS_CLASS = 'christmas';

/** How often a page that stays open (the live display on a kiosk) checks the date and the setting again. */
export const FESTIVE_RECHECK_MS = 60 * 60 * 1000;

/** True from 6 December up to and including 6 January, in local time. */
export function isChristmasSeason(date: Date): boolean {
  const month = date.getMonth();
  const day = date.getDate();
  return (month === 11 && day >= 6) || (month === 0 && day <= 6);
}

export function parseChristmasThemeMode(value: string | null | undefined): ChristmasThemeMode {
  const normalized = value?.trim().toLowerCase();
  return normalized === 'on' || normalized === 'off' ? normalized : 'auto';
}

/** The seasonal (Christmas) look: the admins' setting, the date and the member's own choice on this device. */
@Injectable({ providedIn: 'root' })
export class FestiveService {
  /** HttpClient is looked up when start() loads the setting, so components that only read the look need no HTTP in tests. */
  private readonly injector = inject(Injector);
  private readonly document = inject(DOCUMENT);
  private readonly destroyRef = inject(DestroyRef);

  /** The admins' setting; `auto` until it has loaded. */
  readonly mode = signal<ChristmasThemeMode>('auto');
  readonly today = signal(new Date());
  /** The member's own choice on this device (on unless turned off). */
  readonly enabled = signal(this.readEnabled());

  /** Whether it is Christmas time on the site, whatever the member chose (the settings page only offers the switch then). */
  readonly seasonActive = computed(() => {
    const mode = this.mode();
    return mode === 'on' || (mode === 'auto' && isChristmasSeason(this.today()));
  });

  readonly christmas = computed(() => this.seasonActive() && this.enabled());

  private started = false;

  constructor() {
    effect(() => {
      this.document.documentElement.classList.toggle(CHRISTMAS_CLASS, this.christmas());
    });
  }

  /** Loads the setting and checks again every hour, for pages that stay open across midnight (kiosks). */
  start(): void {
    if (this.started) {
      return;
    }
    this.started = true;
    this.load();
    const timer = setInterval(() => {
      this.today.set(new Date());
      this.load();
    }, FESTIVE_RECHECK_MS);
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }

  setEnabled(enabled: boolean): void {
    this.enabled.set(enabled);
    try {
      if (enabled) {
        localStorage.removeItem(FESTIVE_STORAGE_KEY);
      } else {
        localStorage.setItem(FESTIVE_STORAGE_KEY, 'off');
      }
    } catch {
      // Storage can be unavailable (private mode); the choice then lasts for this visit.
    }
  }

  private load(): void {
    // 204 when the admins never chose: `auto`. A failure keeps what we had; the look is only decoration.
    this.injector.get(HttpClient).get<{ value: string } | null>(`/api/v1/GlobalSettings/${CHRISTMAS_THEME_SETTING}`).subscribe({
      next: (setting) => this.mode.set(parseChristmasThemeMode(setting?.value)),
      error: () => undefined,
    });
  }

  private readEnabled(): boolean {
    try {
      return localStorage.getItem(FESTIVE_STORAGE_KEY) !== 'off';
    } catch {
      return true;
    }
  }
}
