import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { HttpErrorResponse } from '@angular/common/http';
import { of, throwError } from 'rxjs';
import { NoopAnimationsModule } from '@angular/platform-browser/animations';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { vi } from 'vitest';
import LiveDisplayMemesComponent, { MAX_MEME_BYTES } from './live-display-memes.component';
import { LiveDisplayMemeService } from '../services/live-display-meme.service';
import { LiveDisplayMemeDto } from '../../../core/models/live-display-meme.model';

describe('LiveDisplayMemesComponent', () => {
  const meme = (id: string): LiveDisplayMemeDto => ({ id, imageUrl: `/api/v1/blob/meme/image/${id}`, createdOn: '2026-12-16T21:00:00Z' });
  let service: { getAll: ReturnType<typeof vi.fn>; add: ReturnType<typeof vi.fn>; delete: ReturnType<typeof vi.fn> };
  let messages: { add: ReturnType<typeof vi.fn> };

  async function render(memes: LiveDisplayMemeDto[]) {
    service = {
      getAll: vi.fn(() => of(memes)),
      add: vi.fn((file: File) => of(meme(`new-${file.name}`))),
      delete: vi.fn(() => of(undefined)),
    };
    messages = { add: vi.fn() };
    await TestBed.configureTestingModule({
      imports: [LiveDisplayMemesComponent, NoopAnimationsModule],
      providers: [
        provideRouter([]),
        { provide: MessageService, useValue: messages },
        { provide: LiveDisplayMemeService, useValue: service },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(LiveDisplayMemesComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  const files = (...list: File[]) => list as unknown as FileList;
  const image = (name: string, type = 'image/png', size = 10) => new File([new Uint8Array(size)], name, { type });

  it('shows every meme with a delete button', async () => {
    const fixture = await render([meme('a'), meme('b')]);
    const el: HTMLElement = fixture.nativeElement;

    const images = Array.from(el.querySelectorAll('li img')) as HTMLImageElement[];
    expect(images.map((i) => i.getAttribute('src'))).toEqual(['/api/v1/blob/meme/image/a', '/api/v1/blob/meme/image/b']);
    expect(images.every((i) => i.alt === 'Meme')).toBe(true);
    expect(el.querySelectorAll('li p-button').length).toBe(2);
    expect(el.textContent).toContain('2 memes');
  });

  it('shows an empty state without memes', async () => {
    const fixture = await render([]);
    expect(fixture.nativeElement.textContent).toContain('Nog geen memes');
  });

  it('uploads the chosen images in order, skipping the ones it cannot use', async () => {
    const fixture = await render([meme('a')]);
    const component = fixture.componentInstance;

    await component.onFilesSelected(files(image('1.png'), image('photo.heic', 'image/heic'), image('big.jpg', 'image/jpeg', MAX_MEME_BYTES + 1), image('2.jpg', 'image/jpeg')));

    expect(service.add).toHaveBeenCalledTimes(2);
    expect(component.memes().map((m) => m.id)).toEqual(['new-2.jpg', 'new-1.png', 'a']);
    expect(component.uploading()).toBe(false);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'success', detail: '2 memes toegevoegd' }));
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error', detail: expect.stringContaining('photo.heic') }));
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'error', detail: expect.stringContaining('big.jpg') }));
  });

  it("reports the API's reason when an upload is refused", async () => {
    const fixture = await render([]);
    service.add.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 400, error: 'Deze afbeelding kan niet worden gelezen.' })));

    await fixture.componentInstance.onFilesSelected(files(image('x.png')));

    expect(fixture.componentInstance.memes()).toEqual([]);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({
      severity: 'error', detail: 'x.png kon niet worden toegevoegd: Deze afbeelding kan niet worden gelezen.',
    }));
  });

  it('deletes a meme after confirmation', async () => {
    const fixture = await render([meme('a'), meme('b')]);
    const confirmation = fixture.debugElement.injector.get(ConfirmationService);
    vi.spyOn(confirmation, 'confirm').mockImplementation((options) => {
      options.accept?.();
      return confirmation;
    });

    fixture.componentInstance.confirmDelete(meme('a'));

    expect(service.delete).toHaveBeenCalledWith('a');
    expect(fixture.componentInstance.memes().map((m) => m.id)).toEqual(['b']);
  });
});
