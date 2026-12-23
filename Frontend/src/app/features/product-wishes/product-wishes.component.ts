import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { finalize } from 'rxjs';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { TextareaModule } from '@openng/optimus-ui/textarea';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { AuthService } from '../../core/auth/auth.service';
import { ProductWishDto, ProductWishStatus } from '../../core/models/product-wish.model';
import { LanguageService } from '../../core/services/language.service';
import { FilterChipOption, FilterChipsComponent } from '../../shared/components/filter-chips/filter-chips.component';
import { FriendlyDatePipe } from '../../shared/pipes/friendly-date.pipe';
import { ProductWishService } from './services/product-wish.service';
import { LoadErrorComponent } from '../../shared/components/load-error/load-error.component';

/** Limits the API enforces too (ProductWish). */
export const MAX_WISH_NAME = 100;
export const MAX_WISH_NOTE = 300;

/** Puts the wish in its place again after its votes changed: most votes first, then oldest first (like the API). */
export function rankWishes(wishes: ProductWishDto[]): ProductWishDto[] {
  return [...wishes].sort((a, b) => b.voteCount - a.voteCount || a.createdOn.localeCompare(b.createdOn));
}

/**
 * "Productwensen": members suggest products for the bar and upvote each other's wishes; the list is the ranking.
 * Admins mark a wish as added (everyone who wanted it gets a push) or declined.
 */
@Component({
  selector: 'app-product-wishes',
  imports: [ReactiveFormsModule, ButtonModule, CardModule, InputTextModule, TextareaModule, FilterChipsComponent, FriendlyDatePipe, LoadErrorComponent],
  template: `
    <h1 class="text-2xl font-bold m-0 mb-2 text-surface-900 dark:text-surface-0">{{ ls.t().product_wishes }}</h1>
    <p class="mt-0 mb-4 text-surface-600 dark:text-surface-300">{{ ls.t().product_wishes_hint }}</p>

    <div class="grid grid-cols-1 lg:grid-cols-[minmax(0,1fr)_22rem] gap-4 items-start">
      <section class="flex flex-col gap-3 min-w-0" aria-labelledby="wishes-list-title">
        <h2 id="wishes-list-title" class="sr-only">{{ ls.t().product_wishes }}</h2>
        <app-filter-chips [options]="statusOptions()" [label]="ls.t().product_wishes_filter" [(value)]="status" />

        @if (loading() && wishes().length === 0) {
          <p class="m-0 text-surface-500" role="status">{{ ls.t().loading }}</p>
        } @else if (loadError() && wishes().length === 0) {
          <app-load-error [retrying]="loading()" (retry)="load()" />
        } @else if (wishes().length === 0) {
          <div class="rounded-xl p-6 text-center bg-surface-0 dark:bg-surface-900 border border-surface-200 dark:border-surface-700">
            <i class="pi pi-lightbulb text-3xl text-surface-400" aria-hidden="true"></i>
            <p class="m-0 mt-2 text-surface-600 dark:text-surface-300">{{ emptyText() }}</p>
          </div>
        } @else {
          <ol class="list-none m-0 p-0 flex flex-col gap-2">
            @for (wish of wishes(); track wish.id; let i = $index) {
              <li class="wish rounded-xl p-3 sm:p-4 bg-surface-0 dark:bg-surface-900 border border-surface-200 dark:border-surface-700">
                <div class="flex gap-3 items-start">
                @if (status() === 'open') {
                  <span class="rank tabular-nums" [class.rank-top]="i < 3" [attr.aria-label]="ls.translate('product_wishes_rank', { rank: i + 1 })">{{ i + 1 }}</span>
                }
                <div class="flex-1 min-w-0">
                  <p class="m-0 font-semibold text-surface-900 dark:text-surface-0 break-words">{{ wish.name }}</p>
                  @if (wish.note) {
                    <p class="m-0 mt-1 text-sm text-surface-700 dark:text-surface-200 break-words">{{ wish.note }}</p>
                  }
                  <p class="m-0 mt-1 text-xs text-surface-500 dark:text-surface-400">
                    {{ ls.translate('product_wishes_by', { name: wish.createdByName ?? '?' }) }} · {{ wish.createdOn | friendlyDate }}
                    @if (wish.status !== 'open' && wish.statusChangedOn) {
                      · {{ ls.t()[wish.status === 'added' ? 'product_wishes_added_on' : 'product_wishes_declined_on'] }} {{ wish.statusChangedOn | friendlyDate }}
                    }
                  </p>
                </div>
                <button type="button" class="vote" [class.voted]="wish.hasVoted" [attr.aria-pressed]="wish.hasVoted"
                  [disabled]="wish.status !== 'open' || readOnly() || busy() === wish.id"
                  [attr.aria-label]="ls.translate(wish.hasVoted ? 'product_wishes_unvote' : 'product_wishes_vote', { name: wish.name, count: wish.voteCount })"
                  (click)="toggleVote(wish)">
                  <i class="pi" [class.pi-thumbs-up-fill]="wish.hasVoted" [class.pi-thumbs-up]="!wish.hasVoted" aria-hidden="true"></i>
                  <span class="tabular-nums">{{ wish.voteCount }}</span>
                </button>
                </div>
                  @if (canManage() || wish.canDelete) {
                    <div class="flex flex-wrap gap-1 mt-2 -mb-1" [style.padding-left]="status() === 'open' ? '2.75rem' : null">
                      @if (canManage()) {
                        @if (wish.status !== 'added') {
                          <p-button size="small" [text]="true" severity="success" icon="pi pi-check" [label]="ls.t().product_wishes_mark_added"
                            [disabled]="busy() === wish.id" (onClick)="setStatus(wish, 'added')" />
                        }
                        @if (wish.status !== 'declined') {
                          <p-button size="small" [text]="true" severity="secondary" icon="pi pi-ban" [label]="ls.t().product_wishes_mark_declined"
                            [disabled]="busy() === wish.id" (onClick)="setStatus(wish, 'declined')" />
                        }
                        @if (wish.status !== 'open') {
                          <p-button size="small" [text]="true" severity="secondary" icon="pi pi-replay" [label]="ls.t().product_wishes_reopen"
                            [disabled]="busy() === wish.id" (onClick)="setStatus(wish, 'open')" />
                        }
                      }
                      @if (wish.canDelete) {
                        <p-button size="small" [text]="true" severity="danger" icon="pi pi-trash" [label]="ls.t().delete"
                          [disabled]="busy() === wish.id" (onClick)="confirmDelete(wish)" />
                      }
                    </div>
                  }
              </li>
            }
          </ol>
        }
      </section>

      @if (!readOnly()) {
        <p-card class="lg:sticky lg:top-4">
          <h2 class="text-lg font-bold m-0 mb-3">{{ ls.t().product_wishes_new }}</h2>
          <form [formGroup]="form" class="flex flex-col gap-3" (ngSubmit)="create()">
            <div class="flex flex-col gap-2">
              <label for="wish-name">{{ ls.t().product_wishes_name }}</label>
              <input pInputText id="wish-name" formControlName="name" [maxlength]="maxName"
                [placeholder]="ls.t().product_wishes_name_placeholder" class="w-full" />
            </div>
            <div class="flex flex-col gap-2">
              <label for="wish-note">{{ ls.t().product_wishes_note }}</label>
              <textarea pTextarea id="wish-note" formControlName="note" rows="2" [maxlength]="maxNote"
                [placeholder]="ls.t().product_wishes_note_placeholder" class="w-full"></textarea>
            </div>
            <p-button type="submit" icon="pi pi-plus" [label]="ls.t().product_wishes_add" [loading]="creating()"
              [disabled]="form.invalid || creating()" />
          </form>
        </p-card>
      }
    </div>
  `,
  styles: `
    .rank {
      flex: none; width: 2rem; height: 2rem; border-radius: 999px; display: grid; place-items: center; font-weight: 700;
      background: var(--p-surface-100); color: var(--p-surface-700);
    }
    .rank-top { background: var(--p-primary-100); color: var(--p-primary-800); }
    :host-context(.dark) .rank { background: var(--p-surface-800); color: var(--p-surface-200); }
    :host-context(.dark) .rank-top { background: color-mix(in srgb, var(--p-primary-500) 25%, var(--p-surface-900)); color: var(--p-primary-200); }
    .vote {
      flex: none; min-width: 3.5rem; min-height: 3.5rem; border-radius: 0.75rem; display: flex; flex-direction: column;
      align-items: center; justify-content: center; gap: 0.125rem; font-weight: 700; cursor: pointer;
      border: 1px solid var(--p-surface-300); background: transparent; color: var(--p-surface-700);
    }
    .vote.voted { border-color: var(--p-primary-500); background: var(--p-primary-50); color: var(--p-primary-700); }
    .vote:disabled { cursor: default; opacity: 0.7; }
    .vote:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: 2px; }
    :host-context(.dark) .vote { border-color: var(--p-surface-600); color: var(--p-surface-200); }
    :host-context(.dark) .vote.voted {
      background: color-mix(in srgb, var(--p-primary-500) 20%, var(--p-surface-900)); color: var(--p-primary-200);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class ProductWishesComponent {
  private readonly service = inject(ProductWishService);
  private readonly authService = inject(AuthService);
  private readonly messageService = inject(MessageService);
  private readonly confirmationService = inject(ConfirmationService);
  private readonly fb = inject(FormBuilder);
  readonly ls = inject(LanguageService);

  readonly maxName = MAX_WISH_NAME;
  readonly maxNote = MAX_WISH_NOTE;

  readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(MAX_WISH_NAME), Validators.pattern(/\S/)]],
    note: ['', Validators.maxLength(MAX_WISH_NOTE)],
  });

  readonly status = signal<ProductWishStatus>('open');
  readonly wishes = signal<ProductWishDto[]>([]);
  readonly canManage = signal(false);
  readonly loading = signal(false);
  readonly loadError = signal(false);
  readonly creating = signal(false);
  /** The wish a vote, status change or delete is running for. */
  readonly busy = signal<string | null>(null);

  readonly readOnly = computed(() => !!this.authService.currentUser()?.readOnly);
  readonly statusOptions = computed<FilterChipOption<ProductWishStatus>[]>(() => [
    { value: 'open', label: this.ls.t().product_wishes_open },
    { value: 'added', label: this.ls.t().product_wishes_added },
    { value: 'declined', label: this.ls.t().product_wishes_declined },
  ]);
  readonly emptyText = computed(() => {
    const t = this.ls.t();
    switch (this.status()) {
      case 'added': return t.product_wishes_empty_added;
      case 'declined': return t.product_wishes_empty_declined;
      default: return t.product_wishes_empty;
    }
  });

  constructor() {
    effect(() => this.load(this.status()));
  }

  load(status: ProductWishStatus = this.status()): void {
    this.loading.set(true);
    this.service.getAll(status)
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: list => {
          // A slow answer for a filter that was left meanwhile is dropped.
          if (status !== this.status()) return;
          this.wishes.set(list.items ?? []);
          this.canManage.set(!!list.canManage);
          this.loadError.set(false);
        },
        error: () => {
          if (status !== this.status()) return;
          this.wishes.set([]);
          this.loadError.set(true);
        },
      });
  }

  create(): void {
    if (this.form.invalid || this.creating()) return;
    const { name, note } = this.form.getRawValue();
    this.creating.set(true);
    this.service.create({ name: name.trim(), note: note.trim() || null })
      .pipe(finalize(() => this.creating.set(false)))
      .subscribe({
        next: wish => {
          this.form.reset();
          this.messageService.add({ severity: 'success', summary: this.ls.t().product_wishes_created, detail: wish.name });
          if (this.status() === 'open') {
            this.wishes.update(list => rankWishes([...list, wish]));
          } else {
            this.status.set('open');
          }
        },
        error: (err: HttpErrorResponse) => this.toastError(this.problem(err, this.ls.t().product_wishes_create_failed)),
      });
  }

  toggleVote(wish: ProductWishDto): void {
    if (this.busy()) return;
    this.busy.set(wish.id);
    this.service.toggleVote(wish.id)
      .pipe(finalize(() => this.busy.set(null)))
      .subscribe({
        next: updated => this.replace(updated),
        error: (err: HttpErrorResponse) => this.toastError(this.problem(err, this.ls.t().product_wishes_vote_failed)),
      });
  }

  setStatus(wish: ProductWishDto, status: ProductWishStatus): void {
    if (this.busy()) return;
    this.busy.set(wish.id);
    this.service.setStatus(wish.id, status)
      .pipe(finalize(() => this.busy.set(null)))
      .subscribe({
        next: () => {
          // It moves to another filter.
          this.wishes.update(list => list.filter(w => w.id !== wish.id));
          this.messageService.add({ severity: 'success', summary: this.ls.t().product_wishes_status_saved, detail: wish.name });
        },
        error: (err: HttpErrorResponse) => this.toastError(this.problem(err, this.ls.t().product_wishes_update_failed)),
      });
  }

  confirmDelete(wish: ProductWishDto): void {
    this.confirmationService.confirm({
      header: this.ls.t().product_wishes_delete,
      message: this.ls.translate('product_wishes_delete_confirm', { name: wish.name }),
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: this.ls.t().delete,
      rejectLabel: this.ls.t().cancel,
      acceptButtonStyleClass: 'p-button-danger',
      rejectButtonStyleClass: 'p-button-text',
      accept: () => this.delete(wish),
    });
  }

  private delete(wish: ProductWishDto): void {
    this.busy.set(wish.id);
    this.service.delete(wish.id)
      .pipe(finalize(() => this.busy.set(null)))
      .subscribe({
        next: () => this.wishes.update(list => list.filter(w => w.id !== wish.id)),
        error: (err: HttpErrorResponse) => this.toastError(this.problem(err, this.ls.t().product_wishes_delete_failed)),
      });
  }

  private replace(updated: ProductWishDto): void {
    this.wishes.update(list => rankWishes(list.map(w => (w.id === updated.id ? updated : w))));
  }

  private problem(err: HttpErrorResponse, fallback: string): string {
    return (err.status === 400 || err.status === 409) && typeof err.error?.detail === 'string' ? err.error.detail : fallback;
  }

  private toastError(detail: string): void {
    this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
  }
}
