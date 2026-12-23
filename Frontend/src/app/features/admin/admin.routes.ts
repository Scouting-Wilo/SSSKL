import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';
import { featureGuard } from '../../core/services/feature-switches';
import { Routes } from '@angular/router';
import { roleGuard } from '../../core/auth/role.guard';

export const routes: Routes = [
  {
    path: '',
    children: [
      {
        path: 'todo',
        loadComponent: () => import('./todo/admin-todo.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Te doen - SSSKL'
      },
      {
        path: 'treasury',
        loadComponent: () => import('./treasury/treasury.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Penningmeester - SSSKL'
      },
      {
        path: 'products',
        loadComponent: () => import('./products/products.component'),
        canDeactivate: [unsavedChangesGuard],
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Producten Beheren - SSSKL'
      },
      {
        path: 'topups',
        loadComponent: () => import('./topups/topups.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Opwaarderingen Beheren - SSSKL'
      },
      {
        path: 'charges',
        loadComponent: () => import('./charges/member-charge.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Leden Belasten - SSSKL'
      },
      {
        path: 'orders',
        loadComponent: () => import('./orders/orders.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin', 'Kiosk'] },
        title: 'Bestellingen Beheren - SSSKL'
      },
      {
        path: 'announcements',
        loadComponent: () => import('./announcements/announcements.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Mededelingen Beheren - SSSKL'
      },
      {
        path: 'live-display-memes',
        loadComponent: () => import('./live-display-memes/live-display-memes.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Live Display Memes Beheren - SSSKL'
      },
      {
        path: 'invites',
        loadComponent: () => import('./invites/invite-links.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Uitnodigingslinks - SSSKL'
      },
      {
        path: 'users',
        loadComponent: () => import('./users/users.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Gebruikers Beheren - SSSKL'
      },
      {
        path: 'achievements',
        loadComponent: () => import('./achievements/achievements.component'),
        canActivate: [roleGuard, featureGuard('achievements')],
        data: { roles: ['Admin'] },
        title: 'Achievements Beheren - SSSKL'
      },
      {
        path: 'roles',
        loadComponent: () => import('./roles/roles.component').then(m => m.RolesComponent),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Rollen Beheren - SSSKL'
      },
      {
        path: 'notifications',
        loadComponent: () => import('./notifications/admin-notifications.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Notificaties Beheren - SSSKL'
      },
      {
        path: 'audit',
        loadComponent: () => import('./audit/audit-log.component'),
        canActivate: [roleGuard],
        data: { roles: ['Admin'] },
        title: 'Auditlog - SSSKL'
      },
      {
        path: 'global-settings',
        loadComponent: () => import('./global-settings/admin-global-settings.component'),
        canActivate: [roleGuard],
        canDeactivate: [unsavedChangesGuard],
        data: { roles: ['Admin'] },
        title: 'Globale Instellingen Beheren - SSSKL'
      }
    ]
  }
];

export default routes;
