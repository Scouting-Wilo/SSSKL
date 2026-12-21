import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { MessageService } from '@openng/optimus-ui/api';
import { EventService } from '../services/event.service';
import { LanguageService } from '../../../core/services/language.service';
import { AuthService } from '../../../core/auth/auth.service';
import { EventBringItemDto } from '../../../core/models/event.model';

/**
 * "Wie neemt wat mee?": organisers (and admins) list what has to come along, members claim one thing each tap.
 * Hidden when the list is empty and the user can't add to it.
 */
@Component({
  selector: 'app-event-bring-list',
  imports: [ReactiveFormsModule, ButtonModule, CardModule, InputTextModule],
  template: `
    @if (loaded() && (items().length > 0 || canManage())) {
      <p-card [header]="ls.t().bring_list_title">
        @if (items().length === 0) {
          <p class="m-0 text-sm text-surface-500">{{ ls.t().bring_list_empty_manage }}</p>
        }
        <ul class="list-none m-0 p-0 flex flex-col gap-2">
          @for (item of items(); track item.id) {
            <li class="flex items-center gap-2 p-2 rounded-lg bg-surface-50 dark:bg-surface-800">
              <div class="flex-1 min-w-0">
                <div class="font-medium text-surface-900 dark:text-surface-0 break-words">{{ item.name }}</div>
                <div class="text-xs" [class]="item.claimedBy ? 'text-primary-700 dark:text-primary-300' : 'text-surface-500'">
                  @if (!item.claimedBy) {
                    {{ ls.t().bring_list_open }}
                  } @else if (item.claimedBy.userId === userId()) {
                    {{ ls.t().bring_list_by_me }}
                  } @else {
                    {{ ls.translate('bring_list_by', { name: item.claimedBy.userName }) }}
                  }
                </div>
              </div>
              @if (canAct()) {
                @if (!item.claimedBy) {
                  <p-button size="small" [label]="ls.t().bring_list_claim" icon="pi pi-check" [outlined]="true"
                    [loading]="busy() === item.id" (onClick)="claim(item, true)" />
                } @else if (item.claimedBy.userId === userId()) {
                  <p-button size="small" [label]="ls.t().bring_list_unclaim" severity="secondary" [text]="true"
                    [loading]="busy() === item.id" (onClick)="claim(item, false)" />
                } @else if (canManage()) {
                  <p-button size="small" [label]="ls.t().bring_list_free" severity="secondary" [text]="true"
                    [loading]="busy() === item.id" (onClick)="claim(item, false)" />
                }
              }
              @if (canManage()) {
                <p-button size="small" icon="pi pi-trash" severity="danger" [text]="true" [rounded]="true"
                  [ariaLabel]="ls.translate('bring_list_remove', { name: item.name })" (onClick)="remove(item)" />
              }
            </li>
          }
        </ul>
        @if (canManage()) {
          <form class="flex gap-2 mt-3" (submit)="$event.preventDefault(); add()">
            <label for="bring-item" class="sr-only">{{ ls.t().bring_list_add_label }}</label>
            <input pInputText id="bring-item" class="flex-1 min-w-0" [formControl]="newItem" maxlength="100"
              [placeholder]="ls.t().bring_list_add_placeholder" autocomplete="off" />
            <p-button type="submit" icon="pi pi-plus" [label]="ls.t().bring_list_add" [disabled]="newItem.invalid"
              [loading]="adding()" />
          </form>
        }
      </p-card>
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EventBringListComponent {
  private readonly eventService = inject(EventService);
  private readonly messageService = inject(MessageService);
  private readonly auth = inject(AuthService);
  readonly ls = inject(LanguageService);

  readonly eventId = input.required<string>();
  /** Members may claim; others (kiosk, review accounts, no role for the event) only read. */
  readonly canAct = input(false);

  readonly items = signal<EventBringItemDto[]>([]);
  readonly canManage = signal(false);
  readonly loaded = signal(false);
  readonly busy = signal<string | null>(null);
  readonly adding = signal(false);
  readonly userId = computed(() => this.auth.currentUser()?.id ?? null);
  readonly newItem = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/\S/)] });

  constructor() {
    effect(() => this.load(this.eventId()));
  }

  load(id: string): void {
    this.eventService.getBringList(id).subscribe({
      next: (list) => {
        this.items.set(list.items);
        this.canManage.set(list.canManage);
        this.loaded.set(true);
      },
      error: () => this.loaded.set(true),
    });
  }

  add(): void {
    const name = this.newItem.value.trim();
    if (!name) return;
    this.adding.set(true);
    this.eventService.addBringItem(this.eventId(), name).subscribe({
      next: (item) => {
        this.adding.set(false);
        this.items.update((items) => [...items, item]);
        this.newItem.reset();
      },
      error: () => {
        this.adding.set(false);
        this.fail(this.ls.t().bring_list_failed);
      },
    });
  }

  claim(item: EventBringItemDto, claim: boolean): void {
    this.busy.set(item.id);
    this.eventService.claimBringItem(this.eventId(), item.id, claim).subscribe({
      next: (updated) => {
        this.busy.set(null);
        this.items.update((items) => items.map((i) => (i.id === updated.id ? updated : i)));
      },
      error: (err: { status?: number }) => {
        this.busy.set(null);
        this.fail(err?.status === 409 ? this.ls.t().bring_list_taken : this.ls.t().bring_list_failed);
        this.load(this.eventId());
      },
    });
  }

  remove(item: EventBringItemDto): void {
    this.eventService.deleteBringItem(this.eventId(), item.id).subscribe({
      next: () => this.items.update((items) => items.filter((i) => i.id !== item.id)),
      error: () => this.fail(this.ls.t().bring_list_failed),
    });
  }

  private fail(detail: string): void {
    this.messageService.add({ severity: 'warn', summary: 'Fout', detail });
  }
}
