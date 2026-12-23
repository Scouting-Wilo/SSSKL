import { ChangeDetectionStrategy, Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize, map, Observable } from 'rxjs';
import { AvatarModule } from '@openng/optimus-ui/avatar';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { SelectModule } from '@openng/optimus-ui/select';
import { TextareaModule } from '@openng/optimus-ui/textarea';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { AuthService } from '../../core/auth/auth.service';
import { GiftDrawDto, GiftDrawMemberDto, GiftDrawSaveDto } from '../../core/models/gift-draw.model';
import { LanguageService } from '../../core/services/language.service';
import { friendlyDate } from '../../shared/pipes/friendly-date.pipe';
import { ResolveApiUrlPipe } from '../../shared/pipes/resolve-api-url.pipe';
import { fromDateOnly, GiftDrawFormComponent } from './gift-draw-form.component';
import { formatEuro, problemText } from './gift-draw-text';
import { GiftDrawService } from './services/gift-draw.service';

/** Limits the API enforces too (GiftDraw, GiftDrawParticipant). */
export const MIN_DRAW_PARTICIPANTS = 3;
export const MAX_WISHLIST = 500;

/**
 * One gift draw: join or leave, fill in your wish list, and after the draw see (on a tap, so nobody reads along)
 * whom you drew and what they wish for. The organiser and admins add and remove members, draw, undo and edit.
 */
@Component({
  selector: 'app-gift-draw-detail',
  imports: [ReactiveFormsModule, RouterLink, AvatarModule, ButtonModule, CardModule, SelectModule, TextareaModule,
    GiftDrawFormComponent, ResolveApiUrlPipe],
  template: `
    <a routerLink="/lootjes" class="inline-flex items-center gap-2 mb-3 text-primary-700 dark:text-primary-300 no-underline hover:underline">
      <i class="pi pi-arrow-left" aria-hidden="true"></i>{{ ls.t().gift_draws_back }}
    </a>

    @if (loading() && !draw()) {
      <p class="m-0 text-surface-500" role="status">{{ ls.t().loading }}</p>
    } @else if (loadFailed()) {
      <div class="rounded-xl p-6 text-center bg-surface-0 dark:bg-surface-900 border border-surface-200 dark:border-surface-700" role="alert">
        <p class="m-0 mb-3 text-surface-600 dark:text-surface-300">{{ ls.t().load_failed }}</p>
        <p-button icon="pi pi-refresh" [label]="ls.t().gift_draws_retry" [outlined]="true" (onClick)="load()" />
      </div>
    } @else if (draw(); as d) {
      <div class="grid grid-cols-1 lg:grid-cols-[minmax(0,1fr)_22rem] gap-4 items-start">
        <div class="flex flex-col gap-4 min-w-0">
          <p-card>
            @if (editing()) {
              <h1 class="text-xl font-bold m-0 mb-3">{{ ls.t().gift_draws_edit }}</h1>
              <app-gift-draw-form idPrefix="edit-draw" [draw]="d" [saving]="busy()" (saved)="save($event)" (cancelled)="editing.set(false)" />
            } @else {
              <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0 break-words">{{ d.name }}</h1>
              <p class="m-0 mt-1 text-sm text-surface-600 dark:text-surface-300">{{ meta() }}</p>
              @if (d.description) {
                <p class="m-0 mt-3 whitespace-pre-line break-words">{{ d.description }}</p>
              }
              <p class="m-0 mt-3 text-sm font-medium" [class.text-primary-700]="!d.isDrawn" [class.dark:text-primary-300]="!d.isDrawn">
                {{ d.isDrawn ? ls.t().gift_draws_drawn_note : ls.t().gift_draws_open_note }}
              </p>
            }
          </p-card>

          @if (d.recipient; as r) {
            <section class="lot rounded-xl p-4 sm:p-5" aria-labelledby="lot-title">
              <h2 id="lot-title" class="text-lg font-bold m-0 flex items-center gap-2"><i class="pi pi-gift" aria-hidden="true"></i>{{ ls.t().gift_draws_your_lot }}</h2>
              @if (revealed()) {
                <div class="flex items-center gap-3 mt-3">
                  <p-avatar [image]="(r.profilePictureUrl | resolveApiUrl) || undefined" [label]="r.profilePictureUrl ? undefined : initial(r)"
                    shape="circle" size="xlarge" [attr.aria-hidden]="true" />
                  <div class="min-w-0">
                    <p class="m-0 text-sm">{{ ls.t().gift_draws_you_drew }}</p>
                    <p class="m-0 text-2xl font-bold break-words">{{ r.fullName }}</p>
                  </div>
                </div>
                <h3 class="text-base font-semibold m-0 mt-4">{{ ls.translate('gift_draws_their_wishlist', { name: r.fullName }) }}</h3>
                <p class="m-0 mt-1 whitespace-pre-line break-words">{{ r.wishlist || ls.t().gift_draws_no_wishlist_yet }}</p>
                <p-button class="mt-3 block" size="small" [text]="true" icon="pi pi-eye-slash" [label]="ls.t().gift_draws_hide" (onClick)="revealed.set(false)" />
              } @else {
                <p class="m-0 mt-2">{{ ls.t().gift_draws_reveal_hint }}</p>
                <p-button class="mt-3 block" icon="pi pi-eye" [label]="ls.t().gift_draws_reveal" (onClick)="revealed.set(true)" />
              }
            </section>
          } @else if (d.isDrawn && !d.isParticipant) {
            <p class="m-0 text-surface-600 dark:text-surface-300">{{ ls.t().gift_draws_not_in_draw }}</p>
          }

          @if (d.isParticipant && !readOnly()) {
            <p-card>
              <h2 class="text-lg font-bold m-0 mb-1"><label for="wishlist">{{ ls.t().gift_draws_my_wishlist }}</label></h2>
              <p class="m-0 mb-3 text-sm text-surface-600 dark:text-surface-300" id="wishlist-hint">{{ ls.t().gift_draws_my_wishlist_hint }}</p>
              <textarea pTextarea id="wishlist" [formControl]="wishlist" rows="4" [maxlength]="maxWishlist" class="w-full"
                aria-describedby="wishlist-hint" [placeholder]="ls.t().gift_draws_wishlist_placeholder"></textarea>
              <div class="flex items-center gap-3 mt-2">
                <p-button icon="pi pi-check" [label]="ls.t().save" size="small" [loading]="savingWishlist()"
                  [disabled]="wishlist.invalid || !wishlistChanged() || savingWishlist()" (onClick)="saveWishlist()" />
                <small class="text-surface-500 tabular-nums">{{ (wishlist.value ?? '').length }}/{{ maxWishlist }}</small>
              </div>
            </p-card>
          }
        </div>

        <div class="flex flex-col gap-4">
          @if (!d.isDrawn && !readOnly()) {
            @if (d.isParticipant) {
              <p-button icon="pi pi-sign-out" [label]="ls.t().gift_draws_leave" severity="secondary" [outlined]="true" styleClass="w-full"
                [loading]="busy()" (onClick)="run(service.leave(d.id))" />
            } @else {
              <p-button icon="pi pi-user-plus" [label]="ls.t().gift_draws_join" styleClass="w-full" [loading]="busy()" (onClick)="run(service.join(d.id), ls.t().gift_draws_joined)" />
            }
          }

          <p-card>
            <h2 class="text-lg font-bold m-0 mb-3">{{ ls.translate('gift_draws_participants_title', { count: d.participantCount }) }}</h2>
            @if (d.participants.length === 0) {
              <p class="m-0 text-surface-600 dark:text-surface-300">{{ ls.t().gift_draws_no_participants }}</p>
            } @else {
              <ul class="list-none m-0 p-0 flex flex-col gap-2">
                @for (p of d.participants; track p.id) {
                  <li class="flex items-center gap-2">
                    <p-avatar [image]="(p.profilePictureUrl | resolveApiUrl) || undefined" [label]="p.profilePictureUrl ? undefined : initial(p)"
                      shape="circle" [attr.aria-hidden]="true" />
                    <span class="flex-1 min-w-0 truncate">{{ p.fullName }}</span>
                    @if (p.hasWishlist) {
                      <i class="pi pi-list-check text-surface-500" [attr.aria-label]="ls.t().gift_draws_has_wishlist" role="img"
                        [title]="ls.t().gift_draws_has_wishlist"></i>
                    }
                    @if (d.canManage && !d.isDrawn && !readOnly()) {
                      <p-button size="small" [text]="true" [rounded]="true" severity="secondary" icon="pi pi-times"
                        [ariaLabel]="ls.translate('gift_draws_remove', { name: p.fullName })" [disabled]="busy()" (onClick)="remove(p)" />
                    }
                  </li>
                }
              </ul>
            }
            @if (d.canManage && !d.isDrawn && !readOnly()) {
              <div class="flex flex-col gap-2 mt-4">
                <label for="add-member" class="text-sm font-medium">{{ ls.t().gift_draws_add_member }}</label>
                <p-select inputId="add-member" [formControl]="memberToAdd" [options]="addableMembers()" optionLabel="fullName" optionValue="id"
                  [filter]="true" filterBy="fullName" [placeholder]="ls.t().gift_draws_choose_member" [loading]="loadingMembers()"
                  [emptyFilterMessage]="ls.t().no_people_found" [emptyMessage]="ls.t().no_people_found" class="w-full" appendTo="body"
                  (onShow)="loadMembers()" (onChange)="add()"></p-select>
              </div>
            }
          </p-card>

          @if (d.canManage && !readOnly()) {
            <p-card>
              <h2 class="text-lg font-bold m-0 mb-1">{{ ls.t().gift_draws_organiser }}</h2>
              @if (!d.isDrawn) {
                <p class="m-0 mb-3 text-sm text-surface-600 dark:text-surface-300">
                  {{ canDraw() ? ls.t().gift_draws_draw_hint : ls.translate('gift_draws_draw_min', { count: minParticipants }) }}
                </p>
              }
              <div class="flex flex-col gap-2">
                @if (d.isDrawn) {
                  <p-button icon="pi pi-replay" [label]="ls.t().gift_draws_reset" severity="secondary" [outlined]="true" styleClass="w-full"
                    [disabled]="busy()" (onClick)="confirmReset(d)" />
                } @else {
                  <p-button icon="pi pi-gift" [label]="ls.t().gift_draws_draw" styleClass="w-full" [disabled]="!canDraw() || busy()"
                    (onClick)="confirmDraw(d)" />
                }
                @if (!editing()) {
                  <p-button icon="pi pi-pencil" [label]="ls.t().gift_draws_edit" severity="secondary" [text]="true" styleClass="w-full"
                    (onClick)="editing.set(true)" />
                }
                <p-button icon="pi pi-trash" [label]="ls.t().gift_draws_delete" severity="danger" [text]="true" styleClass="w-full"
                  [disabled]="busy()" (onClick)="confirmDelete(d)" />
              </div>
            </p-card>
          }
        </div>
      </div>
    }
  `,
  styles: `
    .lot {
      background: linear-gradient(135deg, var(--p-primary-50), var(--p-surface-0));
      border: 1px solid var(--p-primary-200); color: var(--p-surface-900);
    }
    :host-context(.dark) .lot {
      background: linear-gradient(135deg, color-mix(in srgb, var(--p-primary-500) 22%, var(--p-surface-900)), var(--p-surface-900));
      border-color: color-mix(in srgb, var(--p-primary-500) 40%, var(--p-surface-700)); color: var(--p-surface-0);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class GiftDrawDetailComponent {
  readonly service = inject(GiftDrawService);
  private readonly authService = inject(AuthService);
  private readonly messageService = inject(MessageService);
  private readonly confirmationService = inject(ConfirmationService);
  private readonly router = inject(Router);
  readonly ls = inject(LanguageService);

  /** The route's id; a notification for another draw reuses this page with a new one. */
  readonly id = toSignal(inject(ActivatedRoute).paramMap.pipe(map(p => p.get('id') ?? '')), { initialValue: '' });

  readonly minParticipants = MIN_DRAW_PARTICIPANTS;
  readonly maxWishlist = MAX_WISHLIST;

  readonly draw = signal<GiftDrawDto | null>(null);
  readonly loading = signal(false);
  readonly loadFailed = signal(false);
  readonly busy = signal(false);
  readonly editing = signal(false);
  readonly revealed = signal(false);
  readonly savingWishlist = signal(false);
  readonly members = signal<GiftDrawMemberDto[]>([]);
  readonly loadingMembers = signal(false);

  readonly wishlist = new FormControl<string>('', { nonNullable: true, validators: Validators.maxLength(MAX_WISHLIST) });
  readonly memberToAdd = new FormControl<string | null>(null);
  private readonly wishlistValue = signal('');

  readonly readOnly = computed(() => !!this.authService.currentUser()?.readOnly);
  readonly canDraw = computed(() => (this.draw()?.participantCount ?? 0) >= MIN_DRAW_PARTICIPANTS);
  readonly wishlistChanged = computed(() => this.wishlistValue().trim() !== (this.draw()?.myWishlist ?? ''));
  readonly addableMembers = computed(() => {
    const taken = new Set(this.draw()?.participants.map(p => p.id) ?? []);
    return this.members().filter(m => !taken.has(m.id));
  });
  readonly meta = computed(() => {
    const d = this.draw();
    if (!d) return '';
    const parts = [this.ls.translate('gift_draws_by', { name: d.createdByName ?? '?' })];
    const day = fromDateOnly(d.exchangeOn);
    if (day) parts.push(friendlyDate(day, 'day'));
    if (d.budget) parts.push(this.ls.translate('gift_draws_budget_value', { amount: formatEuro(d.budget) }));
    return parts.join(' · ');
  });

  constructor() {
    this.wishlist.valueChanges.subscribe(v => this.wishlistValue.set(v ?? ''));
    effect(() => {
      if (!this.id()) return;
      untracked(() => {
        this.draw.set(null);
        this.revealed.set(false);
        this.load();
      });
    });
  }

  load(): void {
    this.loading.set(true);
    this.loadFailed.set(false);
    this.service.get(this.id())
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: d => this.apply(d),
        error: (err: HttpErrorResponse) => {
          if (err.status === 404) {
            this.messageService.add({ severity: 'warn', summary: this.ls.t().gift_draws_not_found });
            void this.router.navigate(['/lootjes']);
          } else {
            this.loadFailed.set(true);
          }
        },
      });
  }

  loadMembers(): void {
    if (this.members().length > 0 || this.loadingMembers()) return;
    this.loadingMembers.set(true);
    this.service.getMembers()
      .pipe(finalize(() => this.loadingMembers.set(false)))
      .subscribe({ next: m => this.members.set(m ?? []), error: () => this.toastError(this.ls.t().load_failed) });
  }

  initial(member: GiftDrawMemberDto): string {
    return member.fullName?.substring(0, 1) || '?';
  }

  /** Runs a change that answers with the draw and shows it. */
  run(request: Observable<GiftDrawDto>, success?: string, fallback = this.ls.t().gift_draws_save_failed): void {
    if (this.busy()) return;
    this.busy.set(true);
    request.pipe(finalize(() => this.busy.set(false))).subscribe({
      next: d => {
        this.apply(d);
        if (success) this.messageService.add({ severity: 'success', summary: success });
      },
      error: (err: HttpErrorResponse) => {
        this.toastError(problemText(err, fallback));
        // The draw may have changed under us (someone drew or joined): show what it is now.
        if (err.status === 409) this.load();
      },
    });
  }

  save(dto: GiftDrawSaveDto): void {
    this.run(this.service.update(this.id(), dto), this.ls.t().gift_draws_saved);
  }

  add(): void {
    const userId = this.memberToAdd.value;
    if (!userId) return;
    this.memberToAdd.setValue(null, { emitEvent: false });
    this.run(this.service.addParticipant(this.id(), userId));
  }

  remove(member: GiftDrawMemberDto): void {
    this.run(this.service.removeParticipant(this.id(), member.id));
  }

  saveWishlist(): void {
    if (this.wishlist.invalid || this.savingWishlist()) return;
    this.savingWishlist.set(true);
    this.service.setWishlist(this.id(), this.wishlist.value.trim() || null)
      .pipe(finalize(() => this.savingWishlist.set(false)))
      .subscribe({
        next: d => {
          this.apply(d);
          this.messageService.add({ severity: 'success', summary: this.ls.t().gift_draws_wishlist_saved });
        },
        error: (err: HttpErrorResponse) => this.toastError(problemText(err, this.ls.t().gift_draws_save_failed)),
      });
  }

  confirmDraw(d: GiftDrawDto): void {
    this.confirmationService.confirm({
      header: this.ls.t().gift_draws_draw,
      message: this.ls.translate('gift_draws_draw_confirm', { count: d.participantCount }),
      icon: 'pi pi-gift',
      acceptLabel: this.ls.t().gift_draws_draw,
      rejectLabel: this.ls.t().cancel,
      rejectButtonStyleClass: 'p-button-text',
      accept: () => this.run(this.service.draw(d.id), this.ls.t().gift_draws_drawn),
    });
  }

  confirmReset(d: GiftDrawDto): void {
    this.confirmationService.confirm({
      header: this.ls.t().gift_draws_reset,
      message: this.ls.t().gift_draws_reset_confirm,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: this.ls.t().gift_draws_reset,
      rejectLabel: this.ls.t().cancel,
      acceptButtonStyleClass: 'p-button-danger',
      rejectButtonStyleClass: 'p-button-text',
      accept: () => this.run(this.service.reset(d.id), this.ls.t().gift_draws_reset_done),
    });
  }

  confirmDelete(d: GiftDrawDto): void {
    this.confirmationService.confirm({
      header: this.ls.t().gift_draws_delete,
      message: this.ls.translate('gift_draws_delete_confirm', { name: d.name }),
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: this.ls.t().delete,
      rejectLabel: this.ls.t().cancel,
      acceptButtonStyleClass: 'p-button-danger',
      rejectButtonStyleClass: 'p-button-text',
      accept: () => {
        this.busy.set(true);
        this.service.delete(d.id)
          .pipe(finalize(() => this.busy.set(false)))
          .subscribe({
            next: () => void this.router.navigate(['/lootjes']),
            error: (err: HttpErrorResponse) => this.toastError(problemText(err, this.ls.t().gift_draws_save_failed)),
          });
      },
    });
  }

  private apply(d: GiftDrawDto): void {
    const previous = this.draw();
    // A new lot (after a draw or a redraw) starts hidden again.
    if (previous?.recipient?.id !== d.recipient?.id) this.revealed.set(false);
    this.draw.set(d);
    this.editing.set(false);
    if (!previous || previous.myWishlist !== d.myWishlist || !this.wishlist.dirty) {
      this.wishlist.reset(d.myWishlist ?? '');
      this.wishlistValue.set(d.myWishlist ?? '');
    }
  }

  private toastError(detail: string): void {
    this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
  }
}
