import { ChangeDetectionStrategy, Component, effect, inject, input, output } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CheckboxModule } from '@openng/optimus-ui/checkbox';
import { DatePickerModule } from '@openng/optimus-ui/datepicker';
import { InputNumberModule } from '@openng/optimus-ui/inputnumber';
import { InputTextModule } from '@openng/optimus-ui/inputtext';
import { TextareaModule } from '@openng/optimus-ui/textarea';
import { GiftDrawDto, GiftDrawSaveDto } from '../../core/models/gift-draw.model';
import { LanguageService } from '../../core/services/language.service';

/** Limits the API enforces too (GiftDraw). */
export const MAX_DRAW_NAME = 100;
export const MAX_DRAW_DESCRIPTION = 1000;
export const MAX_DRAW_BUDGET = 1000;

/** yyyy-MM-dd for a local date, as the API reads `exchangeOn`. */
export function toDateOnly(date: Date | null): string | null {
  if (!date) return null;
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`;
}

/** A local Date for a yyyy-MM-dd from the API. */
export function fromDateOnly(value: string | null | undefined): Date | null {
  const match = value ? /^(\d{4})-(\d{2})-(\d{2})/.exec(value) : null;
  return match ? new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3])) : null;
}

/** The fields of a gift draw: a new one (with "Ik doe zelf mee") or an existing one being edited. */
@Component({
  selector: 'app-gift-draw-form',
  imports: [ReactiveFormsModule, ButtonModule, CheckboxModule, DatePickerModule, InputNumberModule, InputTextModule, TextareaModule],
  template: `
    <form [formGroup]="form" class="flex flex-col gap-3" (ngSubmit)="submit()">
      <div class="flex flex-col gap-2">
        <label [for]="idPrefix() + '-name'">{{ ls.t().gift_draws_name }}</label>
        <input pInputText [id]="idPrefix() + '-name'" formControlName="name" [maxlength]="maxName"
          [placeholder]="ls.t().gift_draws_name_placeholder" class="w-full" />
      </div>
      <div class="flex flex-col gap-3">
        <div class="flex flex-col gap-2">
          <label [for]="idPrefix() + '-budget'">{{ ls.t().gift_draws_budget }}</label>
          <p-input-number [inputId]="idPrefix() + '-budget'" formControlName="budget" mode="currency" currency="EUR" locale="nl-NL"
            [min]="0" [max]="maxBudget" [fluid]="true"></p-input-number>
        </div>
        <div class="flex flex-col gap-2">
          <label [for]="idPrefix() + '-date'">{{ ls.t().gift_draws_date }}</label>
          <p-datepicker [inputId]="idPrefix() + '-date'" formControlName="exchangeOn" dateFormat="dd-mm-yy" [showIcon]="true"
            [showButtonBar]="true" [fluid]="true" appendTo="body"></p-datepicker>
        </div>
      </div>
      <div class="flex flex-col gap-2">
        <label [for]="idPrefix() + '-description'">{{ ls.t().gift_draws_description }}</label>
        <textarea pTextarea [id]="idPrefix() + '-description'" formControlName="description" rows="3" [maxlength]="maxDescription"
          [placeholder]="ls.t().gift_draws_description_placeholder" class="w-full"></textarea>
      </div>
      @if (!draw()) {
        <div class="flex items-center gap-2">
          <p-checkbox [inputId]="idPrefix() + '-join'" formControlName="join" [binary]="true"></p-checkbox>
          <label [for]="idPrefix() + '-join'">{{ ls.t().gift_draws_join_self }}</label>
        </div>
      }
      <div class="flex flex-wrap gap-2">
        <p-button type="submit" [icon]="draw() ? 'pi pi-check' : 'pi pi-plus'"
          [label]="draw() ? ls.t().save : ls.t().gift_draws_create" [loading]="saving()" [disabled]="form.invalid || saving()" />
        @if (draw()) {
          <p-button type="button" [text]="true" severity="secondary" [label]="ls.t().cancel" (onClick)="cancelled.emit()" />
        }
      </div>
    </form>
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GiftDrawFormComponent {
  private readonly fb = inject(FormBuilder);
  readonly ls = inject(LanguageService);

  /** The draw being edited; empty for a new one. */
  readonly draw = input<GiftDrawDto | null>(null);
  readonly saving = input(false);
  readonly idPrefix = input('gift-draw');
  readonly saved = output<GiftDrawSaveDto>();
  readonly cancelled = output<void>();

  readonly maxName = MAX_DRAW_NAME;
  readonly maxDescription = MAX_DRAW_DESCRIPTION;
  readonly maxBudget = MAX_DRAW_BUDGET;

  readonly form = this.fb.group({
    name: this.fb.nonNullable.control('', [Validators.required, Validators.maxLength(MAX_DRAW_NAME), Validators.pattern(/\S/)]),
    description: this.fb.nonNullable.control('', Validators.maxLength(MAX_DRAW_DESCRIPTION)),
    budget: this.fb.control<number | null>(null, [Validators.min(0.01), Validators.max(MAX_DRAW_BUDGET)]),
    exchangeOn: this.fb.control<Date | null>(null),
    join: this.fb.nonNullable.control(true),
  });

  constructor() {
    effect(() => {
      const draw = this.draw();
      if (draw) {
        this.form.reset({
          name: draw.name,
          description: draw.description ?? '',
          budget: draw.budget ?? null,
          exchangeOn: fromDateOnly(draw.exchangeOn),
          join: false,
        });
      }
    });
  }

  /** Empties the form after a draw was created. */
  clear(): void {
    this.form.reset({ name: '', description: '', budget: null, exchangeOn: null, join: true });
  }

  submit(): void {
    if (this.form.invalid || this.saving()) return;
    const { name, description, budget, exchangeOn, join } = this.form.getRawValue();
    this.saved.emit({
      name: name.trim(),
      description: description.trim() || null,
      budget: budget || null,
      exchangeOn: toDateOnly(exchangeOn),
      ...(this.draw() ? {} : { join }),
    });
  }
}
