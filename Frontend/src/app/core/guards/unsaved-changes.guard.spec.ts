import { TestBed } from '@angular/core/testing';
import { ConfirmationService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import { HasUnsavedChanges, unsavedChangesGuard, warnBeforeUnload } from './unsaved-changes.guard';

describe('unsavedChangesGuard', () => {
  let confirm: ReturnType<typeof vi.fn>;

  function setup(answer: 'accept' | 'reject') {
    confirm = vi.fn((options: { accept: () => void; reject: () => void; header: string }) => options[answer]());
    TestBed.configureTestingModule({ providers: [{ provide: ConfirmationService, useValue: { confirm } }] });
  }

  // The guard only reads the component, so the route arguments are left out.
  const guard = unsavedChangesGuard as unknown as (component: HasUnsavedChanges) => ReturnType<typeof unsavedChangesGuard>;

  function run(component: HasUnsavedChanges | null) {
    return TestBed.runInInjectionContext(() => guard(component as HasUnsavedChanges));
  }

  it('lets a page without changes go without asking', () => {
    setup('accept');
    expect(run({ hasUnsavedChanges: () => false })).toBe(true);
    expect(confirm).not.toHaveBeenCalled();
  });

  it('lets a page go when nothing is there to ask', () => {
    setup('accept');
    expect(run(null)).toBe(true);
  });

  it('asks before leaving unsaved changes and leaves on "Weggooien"', async () => {
    setup('accept');
    await expect(run({ hasUnsavedChanges: () => true })).resolves.toBe(true);
    expect(confirm).toHaveBeenCalledWith(expect.objectContaining({ header: 'Wijzigingen weggooien?', acceptLabel: 'Weggooien' }));
  });

  it('stays on the page on "Blijven"', async () => {
    setup('reject');
    await expect(run({ hasUnsavedChanges: () => true })).resolves.toBe(false);
  });
});

describe('warnBeforeUnload', () => {
  it('asks the browser to confirm only with unsaved changes', () => {
    const clean = { preventDefault: vi.fn(), returnValue: undefined } as unknown as BeforeUnloadEvent;
    warnBeforeUnload(clean, false);
    expect(clean.preventDefault).not.toHaveBeenCalled();

    const dirty = { preventDefault: vi.fn(), returnValue: undefined } as unknown as BeforeUnloadEvent;
    warnBeforeUnload(dirty, true);
    expect(dirty.preventDefault).toHaveBeenCalled();
  });
});
