import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ButtonModule } from '@openng/optimus-ui/button';
import { SelectModule } from '@openng/optimus-ui/select';
import { MessageService } from '@openng/optimus-ui/api';
import { BirthdayService, daysInMonth } from '../../core/services/birthday.service';
import { LanguageService } from '../../core/services/language.service';

const MONTHS = ['januari', 'februari', 'maart', 'april', 'mei', 'juni', 'juli', 'augustus', 'september', 'oktober', 'november', 'december'];

/** Settings card: the member's birthday, day and month only, opt-in (empty by default). */
@Component({
  selector: 'app-birthday-card',
  imports: [FormsModule, ButtonModule, SelectModule],
  template: `
    <div class="p-4 bg-surface-50 dark:bg-surface-800/50 rounded-lg border border-surface-200 dark:border-surface-700">
      <h3 class="text-xl font-semibold mb-2 flex items-center gap-2">
        <i class="pi pi-gift text-primary" aria-hidden="true"></i>
        {{ ls.t().birthday }}
      </h3>
      <p class="text-sm text-surface-500 mt-0 mb-3">{{ ls.t().birthday_help }}</p>
      <div class="flex flex-wrap items-end gap-3">
        <div class="flex flex-col gap-1">
          <label for="birthday-day" class="text-sm font-medium">{{ ls.t().birthday_day }}</label>
          <p-select inputId="birthday-day" [options]="dayOptions()" optionLabel="label" optionValue="value"
            [ngModel]="day()" (ngModelChange)="day.set($event)" [disabled]="loading()" styleClass="w-28" />
        </div>
        <div class="flex flex-col gap-1">
          <label for="birthday-month" class="text-sm font-medium">{{ ls.t().birthday_month }}</label>
          <p-select inputId="birthday-month" [options]="monthOptions" optionLabel="label" optionValue="value"
            [ngModel]="month()" (ngModelChange)="setMonth($event)" [disabled]="loading()" styleClass="w-40" />
        </div>
        <p-button [label]="ls.t().save" icon="pi pi-check" [loading]="saving()" [disabled]="!canSave()" (onClick)="save()" />
      </div>
    </div>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BirthdayCardComponent implements OnInit {
  readonly ls = inject(LanguageService);
  private readonly service = inject(BirthdayService);
  private readonly messages = inject(MessageService);

  readonly day = signal<number | null>(null);
  readonly month = signal<number | null>(null);
  private readonly saved = signal<{ day: number | null; month: number | null }>({ day: null, month: null });
  readonly loading = signal(true);
  readonly saving = signal(false);

  readonly monthOptions = [{ value: null, label: '—' }, ...MONTHS.map((name, i) => ({ value: i + 1, label: name }))];
  readonly dayOptions = computed(() => {
    const max = this.month() ? daysInMonth(this.month()!) : 31;
    return [{ value: null, label: '—' }, ...Array.from({ length: max }, (_, i) => ({ value: i + 1, label: String(i + 1) }))];
  });

  /** Both set or both empty, and different from what is stored. */
  readonly canSave = computed(() =>
    !this.loading() && !this.saving()
    && (this.day() === null) === (this.month() === null)
    && (this.day() !== this.saved().day || this.month() !== this.saved().month));

  ngOnInit(): void {
    this.service.get().subscribe({
      next: b => {
        this.saved.set({ day: b.day, month: b.month });
        this.day.set(b.day);
        this.month.set(b.month);
        this.loading.set(false);
      },
      error: err => {
        console.error(err);
        this.loading.set(false);
      },
    });
  }

  setMonth(month: number | null): void {
    this.month.set(month);
    const day = this.day();
    if (month && day && day > daysInMonth(month)) {
      this.day.set(daysInMonth(month));
    }
  }

  save(): void {
    if (!this.canSave()) {
      return;
    }
    this.saving.set(true);
    this.service.set({ day: this.day(), month: this.month() }).subscribe({
      next: b => {
        this.saved.set({ day: b.day, month: b.month });
        this.saving.set(false);
        this.messages.add({ severity: 'success', summary: b.day ? this.ls.t().birthday_saved : this.ls.t().birthday_cleared });
      },
      error: err => {
        console.error(err);
        this.saving.set(false);
        this.messages.add({ severity: 'error', summary: this.ls.t().error, detail: err?.error?.detail ?? this.ls.t().birthday_save_failed });
      },
    });
  }
}
