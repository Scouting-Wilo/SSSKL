import { ChangeDetectionStrategy, Component, computed, inject, OnInit, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { MessageService } from '@openng/optimus-ui/api';
import { AuthService } from '../../core/auth/auth.service';
import { GiftDrawDto, GiftDrawSaveDto } from '../../core/models/gift-draw.model';
import { LanguageService } from '../../core/services/language.service';
import { friendlyDate } from '../../shared/pipes/friendly-date.pipe';
import { fromDateOnly, GiftDrawFormComponent } from './gift-draw-form.component';
import { formatEuro, problemText } from './gift-draw-text';
import { GiftDrawService } from './services/gift-draw.service';

/**
 * "Lootjes trekken": the club's gift draws. Members start one, join, and after the organiser drew they see whom
 * they have to buy a present for on the draw's page.
 */
@Component({
  selector: 'app-gift-draws',
  imports: [RouterLink, ButtonModule, CardModule, GiftDrawFormComponent],
  template: `
    <h1 class="text-2xl font-bold m-0 mb-2 text-surface-900 dark:text-surface-0">{{ ls.t().gift_draws }}</h1>
    <p class="mt-0 mb-4 text-surface-600 dark:text-surface-300">{{ ls.t().gift_draws_hint }}</p>

    <div class="grid grid-cols-1 lg:grid-cols-[minmax(0,1fr)_24rem] gap-4 items-start">
      <section class="flex flex-col gap-2 min-w-0" aria-labelledby="draws-title">
        <h2 id="draws-title" class="sr-only">{{ ls.t().gift_draws }}</h2>
        @if (loading() && draws().length === 0) {
          <p class="m-0 text-surface-500" role="status">{{ ls.t().loading }}</p>
        } @else if (loadFailed()) {
          <div class="rounded-xl p-6 text-center bg-surface-0 dark:bg-surface-900 border border-surface-200 dark:border-surface-700" role="alert">
            <p class="m-0 mb-3 text-surface-600 dark:text-surface-300">{{ ls.t().load_failed }}</p>
            <p-button icon="pi pi-refresh" [label]="ls.t().gift_draws_retry" [outlined]="true" (onClick)="load()" />
          </div>
        } @else if (draws().length === 0) {
          <div class="rounded-xl p-6 text-center bg-surface-0 dark:bg-surface-900 border border-surface-200 dark:border-surface-700">
            <i class="pi pi-gift text-3xl text-surface-400" aria-hidden="true"></i>
            <p class="m-0 mt-2 text-surface-600 dark:text-surface-300">{{ ls.t().gift_draws_empty }}</p>
          </div>
        } @else {
          <ul class="list-none m-0 p-0 flex flex-col gap-2">
            @for (draw of draws(); track draw.id) {
              <li>
                <a [routerLink]="['/lootjes', draw.id]"
                  class="draw flex gap-3 items-center rounded-xl p-3 sm:p-4 no-underline bg-surface-0 dark:bg-surface-900 border border-surface-200 dark:border-surface-700">
                  <span class="icon" [class.icon-drawn]="draw.isDrawn" aria-hidden="true"><i class="pi pi-gift"></i></span>
                  <span class="flex-1 min-w-0">
                    <span class="block font-semibold text-surface-900 dark:text-surface-0 break-words">{{ draw.name }}</span>
                    <span class="block mt-1 text-sm text-surface-600 dark:text-surface-300">{{ meta(draw) }}</span>
                    <span class="block mt-1 text-sm font-medium" [class]="statusClass(draw)">{{ status(draw) }}</span>
                  </span>
                  <i class="pi pi-chevron-right text-surface-400" aria-hidden="true"></i>
                </a>
              </li>
            }
          </ul>
        }
      </section>

      @if (!readOnly()) {
        <p-card class="lg:sticky lg:top-4">
          <h2 class="text-lg font-bold m-0 mb-3">{{ ls.t().gift_draws_new }}</h2>
          <app-gift-draw-form idPrefix="new-draw" [saving]="creating()" (saved)="create($event)" />
        </p-card>
      }
    </div>
  `,
  styles: `
    .draw { color: inherit; transition: border-color 0.15s; }
    .draw:hover { border-color: var(--p-primary-400); }
    .draw:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: 2px; }
    .icon {
      flex: none; width: 2.75rem; height: 2.75rem; border-radius: 0.75rem; display: grid; place-items: center; font-size: 1.25rem;
      background: var(--p-surface-100); color: var(--p-surface-600);
    }
    .icon-drawn { background: var(--p-primary-100); color: var(--p-primary-700); }
    :host-context(.dark) .icon { background: var(--p-surface-800); color: var(--p-surface-300); }
    :host-context(.dark) .icon-drawn { background: color-mix(in srgb, var(--p-primary-500) 25%, var(--p-surface-900)); color: var(--p-primary-200); }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class GiftDrawsComponent implements OnInit {
  private readonly service = inject(GiftDrawService);
  private readonly authService = inject(AuthService);
  private readonly messageService = inject(MessageService);
  private readonly router = inject(Router);
  readonly ls = inject(LanguageService);

  private readonly form = viewChild(GiftDrawFormComponent);

  readonly draws = signal<GiftDrawDto[]>([]);
  readonly loading = signal(false);
  readonly loadFailed = signal(false);
  readonly creating = signal(false);
  readonly readOnly = computed(() => !!this.authService.currentUser()?.readOnly);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.loadFailed.set(false);
    this.service.getAll()
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: draws => this.draws.set(draws ?? []),
        error: () => this.loadFailed.set(true),
      });
  }

  create(dto: GiftDrawSaveDto): void {
    this.creating.set(true);
    this.service.create(dto)
      .pipe(finalize(() => this.creating.set(false)))
      .subscribe({
        next: draw => {
          this.form()?.clear();
          this.messageService.add({ severity: 'success', summary: this.ls.t().gift_draws_created, detail: draw.name });
          void this.router.navigate(['/lootjes', draw.id]);
        },
        error: (err: HttpErrorResponse) => this.messageService.add({
          severity: 'error', summary: this.ls.t().error, detail: problemText(err, this.ls.t().gift_draws_save_failed),
        }),
      });
  }

  meta(draw: GiftDrawDto): string {
    const parts: string[] = [];
    const day = fromDateOnly(draw.exchangeOn);
    if (day) parts.push(friendlyDate(day, 'day'));
    if (draw.budget) parts.push(this.ls.translate('gift_draws_budget_value', { amount: formatEuro(draw.budget) }));
    parts.push(this.ls.translate('gift_draws_participants_count', { count: draw.participantCount }));
    return parts.join(' · ');
  }

  status(draw: GiftDrawDto): string {
    const t = this.ls.t();
    if (draw.isDrawn) return draw.recipient ? t.gift_draws_status_have_lot : t.gift_draws_status_drawn;
    return draw.isParticipant ? t.gift_draws_status_joined : t.gift_draws_status_open;
  }

  statusClass(draw: GiftDrawDto): string {
    return draw.isDrawn && draw.recipient || !draw.isDrawn && !draw.isParticipant
      ? 'text-primary-700 dark:text-primary-300'
      : 'text-surface-600 dark:text-surface-300';
  }
}
