import {
  Component,
  Input,
  Output,
  EventEmitter,
  inject,
  ChangeDetectionStrategy,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { CommonModule } from '@angular/common';
import { CardModule } from '@openng/optimus-ui/card';
import { ButtonModule } from '@openng/optimus-ui/button';
import { AvatarModule } from '@openng/optimus-ui/avatar';
import { QuoteDto } from '../../../../core/models/quote.model';
import { QuoteService } from '../../services/quote.service';
import { LanguageService } from '../../../../core/services/language.service';
import { UserProfileDrawerService } from '../../../../core/services/user-profile-drawer.service';
import { ResolveApiUrlPipe } from '../../../../shared/pipes/resolve-api-url.pipe';
import { TooltipModule } from '@openng/optimus-ui/tooltip';

@Component({
  selector: 'app-quote-card',
  standalone: true,
  imports: [CommonModule, RouterLink, CardModule, ButtonModule, AvatarModule, ResolveApiUrlPipe, TooltipModule],
  template: `
    <!-- The quote text is the card's link; its ::after covers the card, the buttons sit above it. -->
    <p-card
      class="quote-card h-full hover:shadow-lg transition-all duration-300 border border-surface-200 dark:border-surface-700 relative overflow-hidden cursor-pointer"
    >
      <div class="flex flex-col gap-4 h-full">
        <!-- Quote Text -->
        <div class="relative">
          <span
            aria-hidden="true"
            class="font-serif text-6xl leading-none select-none text-primary-200 dark:text-primary-900/30 absolute -top-3 -left-2 z-0"
          >&ldquo;</span>
          <a [routerLink]="['/quotes', quote.id]" class="card-link block">
            <p
              class="text-xl font-medium m-0 relative z-10 italic leading-relaxed text-surface-900 dark:text-surface-0 line-clamp-4"
            >
              "{{ quote.text }}"
            </p>
          </a>
        </div>

        <!-- Authors -->
        <div class="flex flex-wrap items-center gap-2 mt-auto">
          <span class="text-sm text-surface-500 font-medium">—</span>
          @for (author of quote.authors; track author.id; let last = $last) {
            <div class="flex items-center gap-1.5 group">
              @if (author.applicationUserId) {
                <button type="button"
                  class="member-link above-link gap-2 group/author"
                  (click)="drawerService.open(author.applicationUserId!)"
                >
                  <p-avatar
                    [image]="
                      ($safeNavigationMigration(author.applicationUser?.profilePictureUrl)
                        | resolveApiUrl) || undefined
                    "
                    [label]="
                      !author.applicationUser?.profilePictureUrl
                        ? $safeNavigationMigration(
                            author.applicationUser?.fullName?.substring(0, 1)
                          )
                        : undefined
                    "
                    shape="circle"
                    size="normal"
                    [class]="'ring-1 ring-surface-200 dark:ring-surface-700 transition-transform group-hover/author:scale-110'"
                    aria-hidden="true"
                  ></p-avatar>
                  <span
                    class="text-sm font-semibold text-surface-700 dark:text-surface-300 group-hover/author:text-primary-500 transition-colors"
                  >
                    {{ author.applicationUser?.fullName }}
                  </span>
                </button>
              } @else {
                <span class="text-sm font-semibold text-surface-700 dark:text-surface-300">
                  {{ author.customName }}
                </span>
              }
              @if (!last) {
                <span class="text-surface-400">&</span>
              }
            </div>
          }
        </div>

        <div class="flex items-center gap-2 text-sm text-surface-500">
          <i class="pi pi-calendar"></i>
          <span class="font-medium text-surface-700 dark:text-surface-200">{{
            quote.dateSaid | date: 'mediumDate'
          }}</span>
        </div>

        <!-- Footer Info & Actions -->
        <div
          class="flex justify-between items-center pt-4 border-t border-surface-100 dark:border-surface-800"
        >
          <div class="flex items-center gap-4">
            <!-- Reactions Count -->
            <button type="button"
              class="vote-button above-link flex items-center gap-1.5 transition-colors group/vote"
              [ngClass]="quote.hasVoted ? 'text-red-500' : 'text-surface-500 hover:text-red-500'"
              [pTooltip]="ls.t().quote_vote"
              [attr.aria-pressed]="!!quote.hasVoted"
              [attr.aria-label]="ls.translate('quote_vote_label', { count: quote.voteCount || 0 })"
              (click)="toggleVote($event)"
            >
              <i
                class="pi transition-transform group-hover/vote:scale-125"
                [ngClass]="quote.hasVoted ? 'pi-heart-fill' : 'pi-heart'"
                aria-hidden="true"
              ></i>
              <span class="text-sm font-bold" aria-hidden="true">{{ quote.voteCount || 0 }}</span>
            </button>
            <!-- Comments Count -->
            <div class="flex items-center gap-1.5 text-surface-500" [pTooltip]="ls.t().quote_comments"
              [attr.aria-label]="ls.translate('quote_comments_label', { count: quote.commentsCount || 0 })" role="img">
              <i class="pi pi-comments text-primary-500" aria-hidden="true"></i>
              <span class="text-sm font-bold" aria-hidden="true">{{ quote.commentsCount || 0 }}</span>
            </div>
          </div>

          <div class="above-link flex items-center gap-1">
            @if (canEdit) {
              <p-button
                icon="pi pi-pencil"
                [text]="true"
                [rounded]="true"
                severity="secondary"
                size="small"
                [ariaLabel]="ls.t().edit"
                (onClick)="$event.stopPropagation(); edit.emit(quote)"
              />
            }
            @if (canDelete) {
              <p-button
                icon="pi pi-trash"
                [text]="true"
                [rounded]="true"
                severity="danger"
                size="small"
                [ariaLabel]="ls.t().delete"
                (onClick)="$event.stopPropagation(); remove.emit(quote)"
              />
            }
          </div>
        </div>
      </div>
    </p-card>
  `,
  changeDetection: ChangeDetectionStrategy.Eager,
  styles: [
    `
      :host ::ng-deep .p-card-body {
        padding: 1.5rem;
      }
      .card-link { color: inherit; text-decoration: none; }
      .card-link::after { content: ''; position: absolute; inset: 0; z-index: 1; }
      .card-link:focus-visible { outline: none; }
      :host ::ng-deep .quote-card:has(.card-link:focus-visible) {
        outline: 2px solid var(--p-primary-500);
        outline-offset: 3px;
      }
      .above-link { position: relative; z-index: 2; }
      .vote-button { background: none; border: 0; padding: .25rem; cursor: pointer; border-radius: .375rem; font: inherit; }
      .vote-button:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: 2px; }
    `,
  ],
})
export class QuoteCardComponent {
  @Input({ required: true }) quote!: QuoteDto;
  @Input() canEdit = false;
  @Input() canDelete = false;
  @Input() showCreator = true;

  @Output() edit = new EventEmitter<QuoteDto>();
  @Output() remove = new EventEmitter<QuoteDto>();
  @Output() voted = new EventEmitter<QuoteDto>();

  ls = inject(LanguageService);
  drawerService = inject(UserProfileDrawerService);
  private router = inject(Router);
  private quoteService = inject(QuoteService);

  toggleVote(event: MouseEvent): void {
    event.stopPropagation();
    this.quoteService.toggleVote(this.quote.id).subscribe(() => {
      this.voted.emit(this.quote);
    });
  }

  navigateToDetail(event: MouseEvent): void {
    // Navigate to detail page
    void this.router.navigate(['/quotes', this.quote.id]);
  }
}
