import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { catchError, forkJoin, map, of } from 'rxjs';
import { GlobalSettingsService } from '../admin/services/global-settings.service';
import { LanguageService } from '../../core/services/language.service';

/** A retention period: its global setting, the default and the texts for "after N days" and "forever". */
const PERIODS = [
  { key: 'RetentionNotificationsDays', fallback: 180, text: 'retention_info_notifications', forever: 'retention_info_forever_notifications' },
  { key: 'RetentionAuditDays', fallback: 730, text: 'retention_info_audit', forever: 'retention_info_forever_audit' },
  { key: 'RetentionPushTokensDays', fallback: 180, text: 'retention_info_push_tokens', forever: 'retention_info_forever_push_tokens' },
  { key: 'RetentionUnconfirmedAccountDays', fallback: 7, text: 'retention_info_unconfirmed', forever: 'retention_info_forever_unconfirmed' },
  { key: 'RetentionEventPhotosDays', fallback: 0, text: 'retention_info_event_photos', forever: 'retention_info_forever_event_photos' },
] as const;

/** The setting as whole days, like the API reads it: the default when unset or not a whole number. */
export function retentionDays(value: string | null | undefined, fallback: number): number {
  const trimmed = (value ?? '').trim();
  return /^\d+$/.test(trimmed) ? Number(trimmed) : fallback;
}

/** "Hoe lang we gegevens bewaren": the data retention periods (global settings), on the personal data tab. */
@Component({
  selector: 'app-retention-info',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
      <h3 class="text-xl font-semibold mb-4 flex items-center gap-2">
        <i class="pi pi-clock text-primary" aria-hidden="true"></i>
        {{ ls.t().retention_info_title }}
      </h3>
      <p class="text-surface-600 dark:text-surface-400 mb-2 leading-relaxed">{{ ls.t().retention_info_intro }}</p>
      <ul class="list-disc pl-6 flex flex-col gap-1 text-surface-600 dark:text-surface-400 leading-relaxed">
        @for (line of lines(); track $index) {
          <li>{{ line }}</li>
        }
      </ul>
    </div>
  `,
})
export class RetentionInfoComponent implements OnInit {
  private readonly settings = inject(GlobalSettingsService);
  readonly ls = inject(LanguageService);

  /** Days per period, in the order of PERIODS; the defaults until the settings are loaded. */
  private readonly days = signal<number[]>(PERIODS.map(p => p.fallback));

  readonly lines = computed(() => {
    const days = this.days();
    return [
      ...PERIODS.map((p, i) => days[i] === 0 ? this.ls.translate(p.forever) : this.ls.translate(p.text, { days: days[i] })),
      this.ls.t().retention_info_orders,
    ];
  });

  ngOnInit(): void {
    forkJoin(PERIODS.map(p => this.settings.getSetting(p.key).pipe(
      map(setting => retentionDays(setting?.value, p.fallback)),
      catchError(() => of(p.fallback)))))
      .subscribe(days => this.days.set(days));
  }
}
