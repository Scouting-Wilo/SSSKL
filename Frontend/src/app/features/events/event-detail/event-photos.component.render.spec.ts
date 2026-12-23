import { TestBed } from '@angular/core/testing';
import { registerLocaleData } from '@angular/common';
import localeNl from '@angular/common/locales/nl';
import { HttpErrorResponse } from '@angular/common/http';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { EventPhotosComponent, MAX_PHOTO_BYTES, photoArchiveName } from './event-photos.component';
import { EventService } from '../services/event.service';
import { EventPhotoDto } from '../../../core/models/event.model';

registerLocaleData(localeNl, 'nl-NL');

function photo(id: string, canDelete = false): EventPhotoDto {
  return {
    id,
    imageUrl: `/api/v1/blob/event/photo/${id}`,
    thumbnailUrl: `/api/v1/blob/event/photo/${id}/thumbnail`,
    uploadedById: 'anna',
    uploadedByName: 'Anna',
    createdOn: '2026-12-20T20:00:00Z',
    canDelete,
  };
}

function fileList(...files: File[]): FileList {
  return files as unknown as FileList;
}

describe('EventPhotosComponent (render)', () => {
  let eventService: Record<string, ReturnType<typeof vi.fn>>;
  let messages: { add: ReturnType<typeof vi.fn> };

  function render(list: object) {
    eventService['getPhotos'].mockReturnValue(of(list));
    TestBed.configureTestingModule({
      imports: [EventPhotosComponent],
      providers: [
        { provide: EventService, useValue: eventService },
        { provide: MessageService, useValue: messages },
      ],
    });
    const fixture = TestBed.createComponent(EventPhotosComponent);
    fixture.componentRef.setInput('eventId', 'e1');
    fixture.detectChanges();
    return { fixture, root: fixture.nativeElement as HTMLElement, component: fixture.componentInstance };
  }

  beforeEach(() => {
    eventService = {
      getPhotos: vi.fn(),
      addPhoto: vi.fn(() => of(photo('new', true))),
      deletePhoto: vi.fn(() => of(void 0)),
      downloadPhotos: vi.fn(() => of(new Blob(['zip']))),
    };
    messages = { add: vi.fn() };
  });

  it('shows nothing without photos for someone who cannot add any', () => {
    const { root } = render({ items: [], canUpload: false, maxPhotos: 100 });
    expect(root.querySelector('p-card')).toBeNull();
  });

  it('invites members to add the first photo', () => {
    const { root } = render({ items: [], canUpload: true, maxPhotos: 100 });
    expect(root.textContent).toContain("Nog geen foto's");
    expect(root.textContent).toContain("Foto's toevoegen");
  });

  it('shows the thumbnails as buttons with the count against the maximum', () => {
    const { root } = render({ items: [photo('a'), photo('b')], canUpload: true, maxPhotos: 100 });
    const tiles = root.querySelectorAll('button.photo-tile');
    expect(tiles.length).toBe(2);
    expect(tiles[0].getAttribute('aria-label')).toBe('Foto van Anna openen');
    expect(tiles[0].querySelector('img')!.getAttribute('src')).toContain('/thumbnail');
    expect(root.textContent).toContain('2 van 100');
  });

  it('opens a photo and steps through them, wrapping around', () => {
    const { fixture, component, root } = render({ items: [photo('a'), photo('b'), photo('c')], canUpload: false, maxPhotos: 100 });
    (root.querySelectorAll('button.photo-tile')[0] as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(component.current()!.id).toBe('a');

    component.step(-1);
    expect(component.current()!.id).toBe('c');
    component.step(1);
    expect(component.current()!.id).toBe('a');
    component.close();
    expect(component.current()).toBeNull();
  });

  it('uploads the chosen photos and skips files that are not images or too large', async () => {
    const { component } = render({ items: [], canUpload: true, maxPhotos: 100 });
    const good = new File(['x'], 'kamp.jpg', { type: 'image/jpeg' });
    const heic = new File(['x'], 'kamp.heic', { type: 'image/heic' });
    const big = new File(['x'], 'groot.png', { type: 'image/png' });
    Object.defineProperty(big, 'size', { value: MAX_PHOTO_BYTES + 1 });

    await component.onFilesSelected(fileList(good, heic, big));

    expect(eventService['addPhoto']).toHaveBeenCalledTimes(1);
    expect(component.photos().map((p) => p.id)).toEqual(['new']);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ severity: 'success', detail: 'Foto toegevoegd.' }));
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: expect.stringContaining('kamp.heic') }));
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: expect.stringContaining('15 MB') }));
  });

  it('stops at the cap and shows the reason from the API', async () => {
    const { component } = render({ items: [], canUpload: true, maxPhotos: 100 });
    eventService['addPhoto'].mockReturnValue(
      throwError(() => new HttpErrorResponse({ status: 409, error: { detail: "Dit evenement heeft al 100 foto's." } })),
    );

    await component.onFilesSelected(fileList(new File(['x'], 'a.jpg', { type: 'image/jpeg' }), new File(['x'], 'b.jpg', { type: 'image/jpeg' })));

    expect(eventService['addPhoto']).toHaveBeenCalledTimes(1);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: "a.jpg kon niet worden toegevoegd: Dit evenement heeft al 100 foto's." }));
  });

  it('disables adding once the event is full', () => {
    const { component } = render({ items: [photo('a')], canUpload: true, maxPhotos: 1 });
    expect(component.full()).toBe(true);
  });

  it('deletes a photo after confirming and keeps the viewer on a neighbour', () => {
    const { fixture, component } = render({ items: [photo('a', true), photo('b', true)], canUpload: true, maxPhotos: 100 });
    const confirmations = fixture.debugElement.injector.get(ConfirmationService);
    const confirm = vi.spyOn(confirmations, 'confirm').mockImplementation((c) => {
      c.accept?.();
      return confirmations;
    });
    component.open(1);

    component.confirmDelete(component.current()!);

    expect(confirm).toHaveBeenCalled();
    expect(eventService['deletePhoto']).toHaveBeenCalledWith('e1', 'b');
    expect(component.photos().map((p) => p.id)).toEqual(['a']);
    expect(component.current()!.id).toBe('a');
  });

  it('offers all photos as one zip named after the event', () => {
    const { fixture, root } = render({ items: [photo('a'), photo('b')], canUpload: false, maxPhotos: 100 });
    fixture.componentRef.setInput('eventTitle', 'Kamp: zomer');
    fixture.detectChanges();
    const createUrl = vi.fn(() => 'blob:zip');
    const revoke = vi.fn();
    Object.assign(URL, { createObjectURL: createUrl, revokeObjectURL: revoke });
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      expect(this.download).toBe("Kamp zomer - foto's.zip");
    });

    const button = Array.from(root.querySelectorAll('button')).find((b) => b.textContent?.includes("Alle foto's downloaden"));
    button!.click();

    expect(eventService['downloadPhotos']).toHaveBeenCalledWith('e1');
    expect(click).toHaveBeenCalled();
    click.mockRestore();
  });

  it('does not offer a download for a single photo, and warns when the download fails', () => {
    const { component, root } = render({ items: [photo('a')], canUpload: false, maxPhotos: 100 });
    expect(root.textContent).not.toContain("Alle foto's downloaden");

    eventService['downloadPhotos'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    component.downloadAll();

    expect(component.downloading()).toBe(false);
    expect(messages.add).toHaveBeenCalledWith(expect.objectContaining({ detail: "De foto's konden niet worden gedownload." }));
  });

  it('names the zip safely', () => {
    expect(photoArchiveName('  ..Bonte/avond..  ')).toBe("Bonte avond - foto's.zip");
    expect(photoArchiveName('...')).toBe("foto's.zip");
    expect(photoArchiveName('a'.repeat(80))).toBe(`${'a'.repeat(60)} - foto's.zip`);
  });
});
