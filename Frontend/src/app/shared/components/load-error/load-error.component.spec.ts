import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { LoadErrorComponent } from './load-error.component';

describe('LoadErrorComponent', () => {
  function create(message: string | null = null) {
    const fixture = TestBed.createComponent(LoadErrorComponent);
    fixture.componentRef.setInput('message', message);
    fixture.detectChanges();
    return fixture;
  }

  it('says loading failed, with the default hint, as an alert', () => {
    const el = create().nativeElement as HTMLElement;
    expect(el.querySelector('[role="alert"]')).toBeTruthy();
    expect(el.textContent).toContain('Laden is mislukt');
    expect(el.textContent).toContain('Controleer je verbinding');
  });

  it('shows a given message and emits retry from its button', () => {
    const fixture = create('De server is even weg.');
    const retry = vi.fn();
    fixture.componentInstance.retry.subscribe(retry);
    const el = fixture.nativeElement as HTMLElement;

    expect(el.textContent).toContain('De server is even weg.');
    el.querySelector<HTMLButtonElement>('button')!.click();
    expect(retry).toHaveBeenCalledTimes(1);
  });
});
