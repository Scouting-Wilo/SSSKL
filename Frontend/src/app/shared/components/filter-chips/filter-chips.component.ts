import { ChangeDetectionStrategy, Component, input, model } from '@angular/core';

export interface FilterChipOption<T extends string> {
  value: T;
  label: string;
}

/**
 * A row of chips of which one is on (a segmented control): toggle buttons with aria-pressed, scrolling sideways on
 * narrow screens. Used for list filters (Mijn saldo, Evenementen).
 */
@Component({
  selector: 'app-filter-chips',
  template: `
    <div class="flex gap-2 overflow-x-auto py-1" role="group" [attr.aria-label]="label()">
      @for (option of options(); track option.value) {
        <button type="button" class="filter-chip" [attr.aria-pressed]="value() === option.value" (click)="value.set(option.value)">
          {{ option.label }}
        </button>
      }
    </div>
  `,
  styles: `
    .filter-chip {
      flex: none; min-height: 2.5rem; padding: 0 1rem; border-radius: 999px; font-weight: 600; cursor: pointer;
      background: var(--p-surface-100); color: var(--p-surface-800); border: 1px solid transparent;
      transition: background-color .15s, border-color .15s;
    }
    .filter-chip[aria-pressed='true'] { background: var(--p-primary-100); color: var(--p-primary-800); border-color: var(--p-primary-500); }
    .filter-chip:focus-visible { outline: 2px solid var(--p-primary-500); outline-offset: 2px; }
    :host-context(.dark) .filter-chip { background: var(--p-surface-800); color: var(--p-surface-100); }
    :host-context(.dark) .filter-chip[aria-pressed='true'] {
      background: color-mix(in srgb, var(--p-primary-500) 22%, var(--p-surface-900)); color: var(--p-primary-200);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class FilterChipsComponent<T extends string> {
  readonly options = input.required<FilterChipOption<T>[]>();
  /** The group's accessible name. */
  readonly label = input.required<string>();
  readonly value = model.required<T>();
}
