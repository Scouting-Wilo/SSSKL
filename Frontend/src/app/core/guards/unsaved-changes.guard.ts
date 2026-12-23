import { inject } from '@angular/core';
import { CanDeactivateFn } from '@angular/router';
import { ConfirmationService } from '@openng/optimus-ui/api';
import { LanguageService } from '../services/language.service';

/** A page with a form that can be left half-filled: the event and poll forms, Globale instellingen. */
export interface HasUnsavedChanges {
  /** True while the form holds changes that weren't saved (false again after a successful save). */
  hasUnsavedChanges(): boolean;
}

/**
 * Asks "Wijzigingen weggooien?" before leaving a page with unsaved changes, in the layout's confirm dialog.
 * Leaving the site or reloading is covered by {@link warnBeforeUnload} on the page itself.
 */
export const unsavedChangesGuard: CanDeactivateFn<HasUnsavedChanges> = (component) => {
  if (!component?.hasUnsavedChanges?.()) return true;
  const confirmation = inject(ConfirmationService);
  const t = inject(LanguageService).t();
  return new Promise<boolean>((resolve) =>
    confirmation.confirm({
      header: t.unsaved_title,
      message: t.unsaved_message,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: t.unsaved_discard,
      rejectLabel: t.unsaved_stay,
      acceptButtonStyleClass: 'p-button-danger',
      rejectButtonStyleClass: 'p-button-text p-button-secondary',
      accept: () => resolve(true),
      reject: () => resolve(false),
      // Closing the dialog any other way (Escape, the close button) keeps the page.
      closeOnEscape: true,
    }),
  );
};

/** For a page's `(window:beforeunload)`: the browser's own "leave site?" question while there are unsaved changes. */
export function warnBeforeUnload(event: BeforeUnloadEvent, unsaved: boolean): void {
  if (!unsaved) return;
  event.preventDefault();
  // Older browsers only ask when returnValue is set.
  event.returnValue = '';
}
