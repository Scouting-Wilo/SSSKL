import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';
import { DialogModule } from '@openng/optimus-ui/dialog';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { EventService } from '../services/event.service';
import { LanguageService } from '../../../core/services/language.service';
import { EventPhotoDto } from '../../../core/models/event.model';
import { ResolveApiUrlPipe } from '../../../shared/pipes/resolve-api-url.pipe';
import { FriendlyDatePipe } from '../../../shared/pipes/friendly-date.pipe';

/** The API re-encodes photos (at most 2048 px); this only keeps the upload itself reasonable. */
export const MAX_PHOTO_BYTES = 15 * 1024 * 1024;

/** The zip's file name: the event's title without characters file systems refuse, like the API's. */
export function photoArchiveName(title: string): string {
  const cleaned = [...title]
    .map((c) => (c.charCodeAt(0) < 32 || '\\/:*?"<>|'.includes(c) ? ' ' : c))
    .join('')
    .split(' ')
    .filter(Boolean)
    .join(' ');
  const name = trimDotsAndSpaces(trimDotsAndSpaces(cleaned).slice(0, 60));
  return name ? `${name} - foto's.zip` : "foto's.zip";
}

function trimDotsAndSpaces(value: string): string {
  let start = 0;
  let end = value.length;
  while (start < end && (value[start] === '.' || value[start] === ' ')) start++;
  while (end > start && (value[end - 1] === '.' || value[end - 1] === ' ')) end--;
  return value.slice(start, end);
}

/**
 * Photos members took at the event: a grid of thumbnails, a viewer with previous/next and delete.
 * Hidden when there are no photos and the user can't add any (kiosks, review accounts).
 */
@Component({
  selector: 'app-event-photos',
  imports: [ButtonModule, CardModule, ConfirmDialogModule, DialogModule, ResolveApiUrlPipe, FriendlyDatePipe],
  template: `
    @if (loaded() && (photos().length > 0 || canUpload())) {
      <p-card>
          <div class="flex flex-wrap items-center justify-between gap-2 mb-3">
            <div>
              <h2 class="m-0 text-xl font-semibold text-surface-900 dark:text-surface-0">{{ ls.t().event_photos_title }}</h2>
              @if (photos().length > 0) {
                <p class="m-0 text-sm text-surface-500">
                  {{ ls.translate('event_photos_count', { count: photos().length, max: maxPhotos() }) }}
                </p>
              }
            </div>
            <div class="flex flex-wrap gap-2">
            @if (photos().length > 1) {
              <p-button icon="pi pi-download" [label]="ls.t().event_photos_download" [outlined]="true" size="small" severity="secondary"
                [loading]="downloading()" [disabled]="downloading()" (onClick)="downloadAll()" />
            }
            @if (canUpload()) {
              <input #photoInput type="file" accept="image/jpeg,image/png,image/webp" multiple class="hidden"
                [attr.aria-label]="ls.t().event_photos_add" (change)="onFilesSelected(photoInput.files); photoInput.value = ''" />
              <p-button icon="pi pi-camera" [label]="ls.t().event_photos_add" [outlined]="true" size="small"
                [loading]="uploading()" [disabled]="uploading() || full()" (onClick)="photoInput.click()" />
            }
            </div>
          </div>
        @if (photos().length === 0) {
          <p class="m-0 text-sm text-surface-500">{{ ls.t().event_photos_empty }}</p>
        } @else {
          <ul class="photo-grid list-none m-0 p-0">
            @for (photo of photos(); track photo.id; let i = $index) {
              <li>
                <button type="button" class="photo-tile block w-full p-0 border-0 rounded-lg overflow-hidden cursor-pointer bg-surface-100 dark:bg-surface-800"
                  [attr.aria-label]="ls.translate('event_photos_open', { name: photo.uploadedByName })" (click)="open(i)">
                  <img [src]="photo.thumbnailUrl | resolveApiUrl" [alt]="ls.translate('event_photos_alt', { name: photo.uploadedByName })"
                    loading="lazy" width="240" height="240" class="block w-full h-full object-cover" />
                </button>
              </li>
            }
          </ul>
        }
      </p-card>

      <p-dialog [visible]="current() !== null" (visibleChange)="$event || close()" [modal]="true" [dismissableMask]="true"
        [draggable]="false" [resizable]="false" [header]="ls.t().event_photos_title" styleClass="w-[min(64rem,96vw)]"
        appendTo="body" maskStyleClass="z-[1100]">
        @if (current(); as photo) {
          <figure class="m-0 flex flex-col gap-3">
            <img [src]="photo.imageUrl | resolveApiUrl" [alt]="ls.translate('event_photos_alt', { name: photo.uploadedByName })"
              class="block w-full max-h-[70vh] object-contain rounded-lg bg-surface-950" />
            <figcaption class="flex flex-wrap items-center gap-2">
              <span class="flex-1 min-w-0 text-sm text-surface-600 dark:text-surface-300">
                {{ ls.translate('event_photos_by', { name: photo.uploadedByName }) }} · {{ photo.createdOn | friendlyDate }}
              </span>
              @if (photos().length > 1) {
                <p-button icon="pi pi-chevron-left" [text]="true" [rounded]="true" [ariaLabel]="ls.t().event_photos_previous" (onClick)="step(-1)" />
                <p-button icon="pi pi-chevron-right" [text]="true" [rounded]="true" [ariaLabel]="ls.t().event_photos_next" (onClick)="step(1)" />
              }
              @if (photo.canDelete) {
                <p-button icon="pi pi-trash" severity="danger" [text]="true" [label]="ls.t().event_photos_delete"
                  [loading]="deleting()" (onClick)="confirmDelete(photo)" />
              }
            </figcaption>
          </figure>
        }
      </p-dialog>
      <p-confirm-dialog key="event-photos" />
    }
  `,
  styles: `
    .photo-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(6rem, 1fr));
      gap: 0.5rem;
    }
    .photo-tile {
      aspect-ratio: 1;
    }
    .photo-tile:focus-visible {
      outline: 2px solid var(--p-primary-color);
      outline-offset: 2px;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [ConfirmationService],
  host: {
    '(document:keydown.arrowleft)': 'current() && step(-1)',
    '(document:keydown.arrowright)': 'current() && step(1)',
  },
})
export class EventPhotosComponent {
  private readonly eventService = inject(EventService);
  private readonly messageService = inject(MessageService);
  private readonly confirmationService = inject(ConfirmationService);
  readonly ls = inject(LanguageService);

  readonly eventId = input.required<string>();
  /** Names the downloaded zip. */
  readonly eventTitle = input('');

  readonly photos = signal<EventPhotoDto[]>([]);
  readonly canUpload = signal(false);
  readonly maxPhotos = signal(0);
  readonly loaded = signal(false);
  readonly uploading = signal(false);
  readonly deleting = signal(false);
  readonly downloading = signal(false);
  readonly index = signal<number | null>(null);
  readonly current = computed(() => {
    const i = this.index();
    return i === null ? null : (this.photos()[i] ?? null);
  });
  readonly full = computed(() => this.maxPhotos() > 0 && this.photos().length >= this.maxPhotos());

  constructor() {
    effect(() => this.load(this.eventId()));
  }

  load(id: string): void {
    this.eventService.getPhotos(id).subscribe({
      next: (list) => {
        this.photos.set(list.items);
        this.canUpload.set(list.canUpload);
        this.maxPhotos.set(list.maxPhotos);
        this.loaded.set(true);
      },
      error: () => this.loaded.set(true),
    });
  }

  open(i: number): void {
    this.index.set(i);
  }

  close(): void {
    this.index.set(null);
  }

  /** Previous (-1) or next (1), wrapping around. */
  step(delta: number): void {
    const i = this.index();
    const count = this.photos().length;
    if (i === null || count === 0) return;
    this.index.set((i + delta + count) % count);
  }

  /** Uploads the chosen files one after the other, skipping (and reporting) the ones that can't be used. */
  async onFilesSelected(files: FileList | null): Promise<void> {
    const chosen = Array.from(files ?? []);
    if (chosen.length === 0) return;

    this.uploading.set(true);
    let added = 0;
    for (const file of chosen) {
      const name = file.name || this.ls.t().event_photos_title;
      const failed = this.ls.translate('event_photos_failed', { name });
      if (this.full()) {
        this.warn(this.ls.translate('event_photos_full', { max: this.maxPhotos() }));
        break;
      }
      if (!/^image\/(jpeg|png|webp)$/.test(file.type)) {
        this.warn(`${failed}: ${this.ls.t().product_picture_type}`);
        continue;
      }
      if (file.size > MAX_PHOTO_BYTES) {
        this.warn(`${failed}: ${this.ls.t().event_photos_too_large}`);
        continue;
      }
      try {
        const photo = await firstValueFrom(this.eventService.addPhoto(this.eventId(), file));
        this.photos.update((list) => [...list, photo]);
        added++;
      } catch (err) {
        const detail = err instanceof HttpErrorResponse ? (err.error?.detail as string | undefined) : undefined;
        this.warn(detail ? `${failed}: ${detail}` : failed);
        if (err instanceof HttpErrorResponse && err.status === 409) break;
      }
    }
    this.uploading.set(false);

    if (added > 0) {
      const detail = added === 1 ? this.ls.t().event_photos_added : this.ls.translate('event_photos_added_many', { count: added });
      this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail });
    }
  }

  /** Saves every photo as one zip, named after the event. */
  downloadAll(): void {
    this.downloading.set(true);
    this.eventService.downloadPhotos(this.eventId()).subscribe({
      next: (zip) => {
        this.downloading.set(false);
        const url = URL.createObjectURL(zip);
        const link = document.createElement('a');
        link.href = url;
        link.download = photoArchiveName(this.eventTitle());
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 0);
      },
      error: () => {
        this.downloading.set(false);
        this.warn(this.ls.t().event_photos_download_failed);
      },
    });
  }

  confirmDelete(photo: EventPhotoDto): void {
    this.confirmationService.confirm({
      key: 'event-photos',
      header: this.ls.t().event_photos_delete,
      message: this.ls.t().event_photos_delete_confirm,
      icon: 'pi pi-exclamation-triangle',
      acceptButtonProps: { label: this.ls.t().event_photos_delete, severity: 'danger' },
      rejectButtonProps: { label: this.ls.t().cancel, severity: 'secondary', outlined: true },
      accept: () => this.delete(photo),
    });
  }

  private delete(photo: EventPhotoDto): void {
    this.deleting.set(true);
    this.eventService.deletePhoto(this.eventId(), photo.id).subscribe({
      next: () => {
        this.deleting.set(false);
        const remaining = this.photos().filter((p) => p.id !== photo.id);
        this.photos.set(remaining);
        const i = this.index();
        this.index.set(remaining.length === 0 || i === null ? null : Math.min(i, remaining.length - 1));
      },
      error: () => {
        this.deleting.set(false);
        this.warn(this.ls.t().event_photos_delete_failed);
      },
    });
  }

  private warn(detail: string): void {
    this.messageService.add({ severity: 'warn', summary: 'Fout', detail });
  }
}
