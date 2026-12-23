import { unsavedChangesGuard } from './core/guards/unsaved-changes.guard';
import { featureGuard } from './core/services/feature-switches';
import { isDevMode } from '@angular/core';
import { nativePageGuard, nativeRouteGuard } from './core/auth/native-route.guard';
import { Routes } from '@angular/router';
import { MessageService, ConfirmationService } from '@openng/optimus-ui/api';
import { authGuard } from './core/auth/auth.guard';
import { roleGuard } from './core/auth/role.guard';
import { unauthGuard } from './core/auth/unauth.guard';
import { quotesGuard } from './core/auth/quotes.guard';
import { membershipGuard, pendingPageGuard } from './core/auth/membership.guard';

const devRoutes = isDevMode() ? [
  {
    path: 'leaderboard/livedisplay/dev',
    loadComponent: () => import('./features/leaderboard/live-display/dev-live-display.component').then(m => m.DevLiveDisplayComponent),
    title: 'Dev: Live Display Scaling Test - SSSKL'
  },
  {
    path: 'pos/dev',
    loadComponent: () => import('./features/pos/pos-demo.component').then(m => m.PosDemoComponent),
    title: 'Dev: POS Demo - SSSKL'
  }
] : [];

export const routes: Routes = [
  ...devRoutes,
  {
    path: 'login',
    loadComponent: () => import('./features/auth/login.component'),
    canActivate: [unauthGuard],
    title: 'Login - SSSKL'
  },
  {
    path: 'error',
    loadComponent: () => import('./features/error/error.component'),
    title: 'Fout - SSSKL'
  },
  {
    path: 'register',
    loadComponent: () => import('./features/auth/register.component'),
    canActivate: [unauthGuard],
    title: 'Registreren - SSSKL'
  },
  {
    path: 'confirm-email',
    loadComponent: () => import('./features/auth/confirm-email.component')
  },
  {
    path: 'resend-confirmation-email',
    loadComponent: () => import('./features/auth/resend-confirmation-email.component')
  },
  {
    path: 'forgot-password',
    loadComponent: () => import('./features/auth/forgot-password.component')
  },
  {
    path: 'reset-password',
    loadComponent: () => import('./features/auth/reset-password.component')
  },
  {
    path: 'leaderboard/livedisplay',
    loadComponent: () => import('./features/leaderboard/live-display/live-display.component').then(m => m.LiveDisplayComponent),
    title: 'Live Leaderboard - SSSKL'
  },
  {
    path: 'leaderboard/livedisplay/:id',
    loadComponent: () => import('./features/leaderboard/live-display/live-display.component').then(m => m.LiveDisplayComponent),
    title: 'Live Leaderboard - SSSKL'
  },
  {
    path: '',
    loadComponent: () => import('./layout/main-layout/main-layout.component').then(m => m.MainLayoutComponent),
    providers: [MessageService, ConfirmationService],
    // Accounts waiting for approval only see the pending page, settings and about.
    canActivateChild: [membershipGuard],
    children: [
      {
        path: 'pending',
        loadComponent: () => import('./features/pending/pending.component'),
        canActivate: [authGuard, pendingPageGuard],
        title: 'Wacht op goedkeuring - SSSKL'
      },
      {
        path: 'leaderboard',
        loadComponent: () => import('./features/leaderboard/leaderboard.component'),
        canActivate: [nativePageGuard],
        title: 'Leaderboard - SSSKL'
      },
      {
        path: '',
        loadComponent: () => import('./features/homepage/homepage.component'),
        canActivate: [unauthGuard],
        title: 'Home - SSSKL'
      },
      {
        path: 'about',
        loadComponent: () => import('./features/homepage/homepage.component'),
        canActivate: [authGuard, nativePageGuard],
        title: 'Over SSSKL - SSSKL'
      },
      {
        path: 'discover',
        loadComponent: () => import('./features/discover/discover.component'),
        canActivate: [authGuard, nativePageGuard],
        title: 'Ontdek SSSKL'
      },
      {
        path: 'pos',
        loadComponent: () => import('./features/pos/pos.component'),
        canActivate: [authGuard, nativeRouteGuard('pos')],
        title: 'Bestellen - SSSKL'
      },
      {
        path: 'admin',
        canActivate: [authGuard, roleGuard],
        data: { roles: ['Admin', 'Kiosk'] },
        loadChildren: () => import('./features/admin/admin.routes')
      },
      {
        path: 'settings',
        loadComponent: () => import('./features/settings/settings.component'),
        // The mobile app has native settings; it opens single tabs here with ?tab=.
        canActivate: [authGuard, nativeRouteGuard('settings', (route) => !route.queryParamMap.has('tab'))],
        title: 'Instellingen - SSSKL'
      },
      {
        path: 'jaaroverzicht',
        loadComponent: () => import('./features/year-in-review/year-in-review.component'),
        canActivate: [authGuard, featureGuard('yearInReview')],
        title: 'Jaaroverzicht - SSSKL'
      },
      {
        path: 'stats',
        loadComponent: () => import('./features/stats/stats.component').then(m => m.StatsComponent),
        canActivate: [authGuard, nativePageGuard],
        title: 'Mijn Statistieken - SSSKL'
      },
      {
        path: 'orders',
        canActivate: [authGuard],
        children: [
          {
            path: 'personal',
            loadComponent: () => import('./features/orders/personal-orders.component'),
            canActivate: [nativePageGuard],
            title: 'Mijn Bestellingen - SSSKL'
          },
          {
            path: 'saldo',
            loadComponent: () => import('./features/top-ups/personal-top-ups.component'),
            canActivate: [nativePageGuard],
            title: 'Mijn Saldo - SSSKL'
          },
          {
            path: 'transfer',
            loadComponent: () => import('./features/saldo-transfer/saldo-transfer.component'),
            canActivate: [roleGuard, featureGuard('saldoTransfers'), nativePageGuard],
            data: { roles: ['Admin', 'User', 'Reviewer'] },
            title: 'Saldo overmaken - SSSKL'
          }
        ]
      },
      {
        path: 'users',
        loadComponent: () => import('./features/users/users-overview.component'),
        canActivate: [authGuard, nativePageGuard],
        title: 'Gebruikersoverzicht - SSSKL'
      },
      {
        path: 'achievements',
        loadComponent: () => import('./features/achievements/achievements.component'),
        canActivate: [authGuard, featureGuard('achievements'), nativePageGuard],
        title: 'Achievements - SSSKL'
      },
      {
        path: 'profile',
        loadComponent: () => import('./features/profile/profile.component'),
        canActivate: [authGuard, roleGuard, nativePageGuard],
        data: { roles: ['Admin', 'User', 'Reviewer'] },
        title: 'Profiel - SSSKL'
      },
      {
        path: 'more',
        loadComponent: () => import('./features/more/more.component'),
        canActivate: [authGuard],
        title: 'Meer - SSSKL'
      },
      {
        path: 'notifications',
        loadComponent: () => import('./features/notifications/notifications.component').then(m => m.NotificationsComponent),
        canActivate: [authGuard, nativePageGuard],
        title: 'Notificaties - SSSKL'
      },
      {
        path: 'achievements/:id',
        loadComponent: () => import('./features/achievements/achievement-detail/achievement-detail.component'),
        canActivate: [authGuard, featureGuard('achievements'), nativePageGuard],
        title: 'Achievement - SSSKL'
      },
      {
        path: 'events',
        canActivateChild: [featureGuard('events')],
        children: [
          {
            path: '',
            loadComponent: () => import('./features/events/events.component'),
            canActivate: [authGuard, nativePageGuard],
            title: 'Evenementen - SSSKL'
          },
          {
            path: 'new',
            loadComponent: () => import('./features/events/event-edit/event-edit.component'),
            canActivate: [authGuard, roleGuard, nativePageGuard],
            canDeactivate: [unsavedChangesGuard],
            data: { roles: ['Admin', 'User'] },
            title: 'Evenement Toevoegen - SSSKL'
          },
          {
            // The poll form stays in the SPA (the app shows it in its WebView), so no nativePageGuard.
            path: 'polls/new',
            loadComponent: () => import('./features/events/polls/event-poll-edit.component'),
            canActivate: [authGuard, roleGuard, featureGuard('eventPolls')],
            canDeactivate: [unsavedChangesGuard],
            data: { roles: ['Admin', 'User'] },
            title: 'Nieuwe peiling - SSSKL'
          },
          {
            path: 'polls/:id',
            loadComponent: () => import('./features/events/polls/event-poll-detail.component'),
            canActivate: [authGuard, roleGuard, featureGuard('eventPolls'), nativePageGuard],
            data: { roles: ['Admin', 'User'] },
            title: 'Datumpeiling - SSSKL'
          },
          {
            path: 'polls/:id/edit',
            loadComponent: () => import('./features/events/polls/event-poll-edit.component'),
            canActivate: [authGuard, roleGuard, featureGuard('eventPolls')],
            canDeactivate: [unsavedChangesGuard],
            data: { roles: ['Admin', 'User'] },
            title: 'Peiling bewerken - SSSKL'
          },
          {
            path: ':id',
            loadComponent: () => import('./features/events/event-detail/event-detail.component'),
            canActivate: [nativePageGuard],
            title: 'Evenement - SSSKL'
          },
          {
            path: ':id/edit',
            loadComponent: () => import('./features/events/event-edit/event-edit.component'),
            canActivate: [authGuard, roleGuard, nativePageGuard],
            canDeactivate: [unsavedChangesGuard],
            data: { roles: ['Admin', 'User'] },
            title: 'Evenement Bewerken - SSSKL'
          }
        ]
      },
      {
        path: 'product-wishes',
        loadComponent: () => import('./features/product-wishes/product-wishes.component'),
        canActivate: [authGuard, roleGuard, featureGuard('productWishes'), nativePageGuard],
        data: { roles: ['Admin', 'User', 'Reviewer'] },
        title: 'Productwensen - SSSKL'
      },
      {
        path: 'lootjes',
        loadComponent: () => import('./features/gift-draws/gift-draws.component'),
        canActivate: [authGuard, roleGuard, featureGuard('giftDraws')],
        data: { roles: ['Admin', 'User', 'Reviewer'] },
        title: 'Lootjes trekken - SSSKL'
      },
      {
        path: 'lootjes/:id',
        loadComponent: () => import('./features/gift-draws/gift-draw-detail.component'),
        canActivate: [authGuard, roleGuard, featureGuard('giftDraws')],
        data: { roles: ['Admin', 'User', 'Reviewer'] },
        title: 'Lootjes trekken - SSSKL'
      },
      {
        path: 'quotes',
        canActivateChild: [featureGuard('quotes')],
        children: [
          {
            path: '',
            loadComponent: () => import('./features/quotes/quotes.component'),
            // ?new and ?edit= open the form, which the app shows in the WebView.
            canActivate: [authGuard, quotesGuard, nativePageGuard],
            title: 'Quotes - SSSKL'
          },
          {
            path: ':id',
            loadComponent: () => import('./features/quotes/pages/quote-detail/quote-detail.component').then(m => m.QuoteDetailComponent),
            canActivate: [authGuard, quotesGuard, nativePageGuard],
            title: 'Quote - SSSKL'
          }
        ]
      }
    ]
  },
  { path: 'personal', redirectTo: 'orders/personal', pathMatch: 'full' },
  { path: '404', loadComponent: () => import('./features/error/error.component'), data: { code: '404' }, title: 'Pagina niet gevonden - SSSKL' },
  { path: '**', redirectTo: '404' }
];
