import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { OnboardingService } from './onboarding.service';
import { OnboardingDto } from '../../core/models/onboarding.model';
import { AuthService } from '../../core/auth/auth.service';
import { EmbeddedService } from '../../core/services/embedded.service';
import { LanguageService } from '../../core/services/language.service';
import { UserProfileDrawerService } from '../../core/services/user-profile-drawer.service';

type StepId = 'passkey' | 'push' | 'picture' | 'calendar';

interface OnboardingStep {
  id: StepId;
  title: string;
  description: string;
  icon: string;
  done: boolean;
  /** Where the step is done; the picture step opens the profile drawer instead. */
  link?: { path: string; queryParams?: Record<string, string> };
}

/**
 * "Aan de slag": a dismissible checklist for new members (passkey, push notifications, profile picture, calendar
 * feed). Each step ticks itself once done; the card goes away when everything is done or the member closes it,
 * which the API stores so it stays closed on every device. Members only, and not inside the mobile app, which
 * shows the same list on its Profiel tab.
 *
 * On the "Ontdek SSSKL" page (`inPage`) the list always shows, done or closed, without a close button.
 */
@Component({
  selector: 'app-onboarding-card',
  imports: [RouterLink, ButtonModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (visible()) {
      <section class="mb-6 p-4 rounded-2xl border border-surface-200 dark:border-surface-700 bg-surface-0 dark:bg-surface-900"
               aria-labelledby="onboarding-title">
        <div class="flex items-start justify-between gap-3 mb-3">
          <div>
            <h2 id="onboarding-title" class="text-lg font-semibold m-0">{{ ls.t().onboarding_title }}</h2>
            <p class="m-0 text-sm text-surface-600 dark:text-surface-300">
              {{ ls.t().onboarding_desc }}
              <span class="whitespace-nowrap">({{ ls.translate('onboarding_progress', { done: doneCount(), total: steps().length }) }})</span>
            </p>
          </div>
          @if (!inPage()) {
            <p-button icon="pi pi-times" [text]="true" [rounded]="true" severity="secondary"
                      [ariaLabel]="ls.t().onboarding_dismiss" (onClick)="dismiss()" />
          }
        </div>
        <ul class="list-none m-0 p-0 grid grid-cols-1 sm:grid-cols-2 gap-2">
          @for (step of steps(); track step.id) {
            <li>
              @if (step.done) {
                <div class="flex items-center gap-3 p-3 rounded-xl bg-surface-50 dark:bg-surface-800 border border-transparent text-surface-600 dark:text-surface-300">
                  <i class="pi pi-check-circle text-green-600 dark:text-green-400 text-xl" aria-hidden="true"></i>
                  <span class="flex flex-col min-w-0">
                    <span class="font-medium line-through">{{ step.title }}</span>
                    <span class="sr-only">{{ ls.t().onboarding_done }}</span>
                  </span>
                </div>
              } @else if (step.link; as link) {
                <a class="flex items-center gap-3 p-3 rounded-xl bg-surface-50 dark:bg-surface-800 border border-transparent text-inherit no-underline cursor-pointer hover:border-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary" [routerLink]="link.path" [queryParams]="link.queryParams">
                  <i [class]="'pi ' + step.icon + ' text-primary text-xl'" aria-hidden="true"></i>
                  <span class="flex flex-col min-w-0">
                    <span class="font-medium">{{ step.title }}</span>
                    <span class="text-sm text-surface-600 dark:text-surface-300">{{ step.description }}</span>
                  </span>
                  <i class="pi pi-chevron-right ml-auto text-surface-500" aria-hidden="true"></i>
                </a>
              } @else {
                <button type="button" class="flex items-center gap-3 p-3 rounded-xl bg-surface-50 dark:bg-surface-800 border border-transparent text-inherit no-underline cursor-pointer hover:border-primary focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-primary w-full text-left" (click)="openProfile()">
                  <i [class]="'pi ' + step.icon + ' text-primary text-xl'" aria-hidden="true"></i>
                  <span class="flex flex-col min-w-0">
                    <span class="font-medium">{{ step.title }}</span>
                    <span class="text-sm text-surface-600 dark:text-surface-300">{{ step.description }}</span>
                  </span>
                  <i class="pi pi-chevron-right ml-auto text-surface-500" aria-hidden="true"></i>
                </button>
              }
            </li>
          }
        </ul>
      </section>
    }
  `,
})
export class OnboardingCardComponent {
  private readonly onboarding = inject(OnboardingService);
  private readonly auth = inject(AuthService);
  private readonly embedded = inject(EmbeddedService);
  private readonly drawer = inject(UserProfileDrawerService);
  readonly ls = inject(LanguageService);

  /** On the "Ontdek SSSKL" page: always shown (also when done or closed), no close button. */
  readonly inPage = input(false);

  readonly state = signal<OnboardingDto | null>(null);
  private readonly dismissed = signal(false);

  /** Members (User role) in the browser; not kiosk accounts, guests or the mobile app. */
  readonly isMember = computed(() => {
    const roles = this.auth.currentUser()?.roles ?? [];
    return roles.includes('User') && !roles.includes('Kiosk') && !this.embedded.isEmbedded;
  });

  readonly steps = computed<OnboardingStep[]>(() => {
    const s = this.state();
    const t = this.ls.t();
    if (!s) return [];
    const steps: OnboardingStep[] = [
      { id: 'passkey', title: t.onboarding_passkey, description: t.onboarding_passkey_desc, icon: 'pi-key', done: s.hasPasskey,
        link: { path: '/settings', queryParams: { tab: 'security' } } },
      { id: 'push', title: t.onboarding_push, description: t.onboarding_push_desc, icon: 'pi-bell', done: s.hasPush,
        link: { path: '/settings' } },
      { id: 'picture', title: t.onboarding_picture, description: t.onboarding_picture_desc, icon: 'pi-camera', done: s.hasProfilePicture },
      { id: 'calendar', title: t.onboarding_calendar, description: t.onboarding_calendar_desc, icon: 'pi-calendar-plus', done: s.hasCalendarFeed,
        link: { path: '/events', queryParams: { calendar: '1' } } },
    ];
    // The calendar feed is part of events: without them there is nothing to subscribe to.
    return (this.auth.currentUser()?.disabledFeatures ?? []).includes('events') ? steps.filter(step => step.id !== 'calendar') : steps;
  });

  readonly doneCount = computed(() => this.steps().filter(s => s.done).length);

  readonly visible = computed(() => {
    const s = this.state();
    if (this.inPage()) return this.isMember() && !!s;
    return this.isMember() && !!s && !s.dismissed && !this.dismissed() && this.doneCount() < this.steps().length;
  });

  constructor() {
    // Loads once the signed-in user (and so the role) is known.
    effect(() => {
      if (this.isMember()) untracked(() => this.load());
    });
    // The picture step opens the profile drawer on this page: check again once it closes.
    let wasOpen = false;
    effect(() => {
      const open = this.drawer.drawerVisible();
      if (wasOpen && !open && untracked(() => this.isMember())) untracked(() => this.load());
      wasOpen = open;
    });
  }

  openProfile(): void {
    const id = this.auth.currentUser()?.id;
    if (id) this.drawer.open(id);
  }

  dismiss(): void {
    // Hide at once; a failed request only means it shows again next time.
    this.dismissed.set(true);
    this.onboarding.dismiss().subscribe({ error: () => undefined });
  }

  private load(): void {
    this.onboarding.get().subscribe({
      next: state => this.state.set(state),
      // No checklist is better than an error on the POS.
      error: () => this.state.set(null),
    });
  }
}
