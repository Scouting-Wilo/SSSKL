import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { ButtonModule } from '@openng/optimus-ui/button';
import { CardModule } from '@openng/optimus-ui/card';
import { ConfirmDialogModule } from '@openng/optimus-ui/confirmdialog';
import { SkeletonModule } from '@openng/optimus-ui/skeleton';
import { ConfirmationService, MessageService } from '@openng/optimus-ui/api';
import { LiveDisplayMemeDto } from '../../../core/models/live-display-meme.model';
import { LanguageService } from '../../../core/services/language.service';
import { ResolveApiUrlPipe } from '../../../shared/pipes/resolve-api-url.pipe';
import { LiveDisplayMemeService } from '../services/live-display-meme.service';

/** The API re-encodes larger photos; this only keeps the upload itself reasonable. */
export const MAX_MEME_BYTES = 10 * 1024 * 1024;

/** Admin page: the pictures the live display shows between the product leaderboards. */
@Component({
  selector: 'app-live-display-memes',
  imports: [ButtonModule, CardModule, ConfirmDialogModule, SkeletonModule, RouterLink, ResolveApiUrlPipe],
  template: `
    <div class="flex flex-wrap justify-between items-center gap-2 mb-4">
      <div>
        <h1 class="text-2xl font-bold m-0 text-surface-900 dark:text-surface-0">{{ ls.t().live_display_memes }}</h1>
        @if (!loading()) {
          <p class="m-0 mt-1 text-sm text-surface-600 dark:text-surface-400">{{ ls.translate('meme_count', { count: memes().length }) }}</p>
        }
      </div>
      <div class="flex flex-wrap gap-2">
        <input #memeInput type="file" accept="image/jpeg,image/png,image/webp" multiple class="hidden" id="meme-input"
          [attr.aria-label]="ls.t().add_memes" (change)="onFilesSelected(memeInput.files); memeInput.value = ''" />
        <p-button icon="pi pi-upload" [label]="ls.t().add_memes" (onClick)="memeInput.click()" [loading]="uploading()"
          [disabled]="uploading()"></p-button>
        <p-button icon="pi pi-desktop" [label]="ls.t().open_live_display" [outlined]="true" routerLink="/leaderboard/livedisplay"></p-button>
        <p-button icon="pi pi-refresh" [rounded]="true" [text]="true" (onClick)="load()" [ariaLabel]="ls.t().refresh"></p-button>
      </div>
    </div>

    <p-confirm-dialog></p-confirm-dialog>

    <p-card>
      <p class="mt-0 mb-1 text-surface-700 dark:text-surface-300">{{ ls.t().live_display_memes_intro }}</p>
      <p class="mt-0 mb-4 text-sm text-surface-500 dark:text-surface-400">{{ ls.t().meme_file_hint }}</p>

      @if (loading()) {
        <div class="meme-grid" aria-busy="true">
          @for (i of placeholders; track i) {
            <p-skeleton height="10rem" borderRadius="0.75rem"></p-skeleton>
          }
        </div>
      } @else if (memes().length === 0) {
        <div class="flex flex-col items-center gap-3 py-10 text-center text-surface-500 dark:text-surface-400">
          <i class="pi pi-images text-4xl" aria-hidden="true"></i>
          <p class="m-0">{{ ls.t().no_memes }}</p>
        </div>
      } @else {
        <ul class="meme-grid list-none m-0 p-0">
          @for (meme of memes(); track meme.id) {
            <li class="meme-tile relative rounded-xl overflow-hidden bg-surface-100 dark:bg-surface-800">
              <img [src]="meme.imageUrl | resolveApiUrl" [alt]="ls.t().meme_alt" loading="lazy"
                class="w-full h-40 object-contain block" />
              <p-button icon="pi pi-trash" severity="danger" [rounded]="true" size="small"
                class="absolute top-2 right-2" [loading]="deletingId() === meme.id"
                (onClick)="confirmDelete(meme)" [ariaLabel]="ls.t().delete_meme"></p-button>
            </li>
          }
        </ul>
      }
    </p-card>
  `,
  styles: `
    .meme-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(12rem, 1fr));
      gap: 1rem;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [ConfirmationService]
})
export default class LiveDisplayMemesComponent implements OnInit {
  private readonly memeService = inject(LiveDisplayMemeService);
  private readonly messageService = inject(MessageService);
  private readonly confirmationService = inject(ConfirmationService);
  readonly ls = inject(LanguageService);

  readonly placeholders = [1, 2, 3, 4];
  readonly memes = signal<LiveDisplayMemeDto[]>([]);
  readonly loading = signal(true);
  readonly uploading = signal(false);
  readonly deletingId = signal<string | null>(null);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.memeService.getAll().subscribe({
      next: memes => {
        this.memes.set(memes);
        this.loading.set(false);
      },
      error: () => {
        this.showError(this.ls.t().load_failed);
        this.loading.set(false);
      }
    });
  }

  /** Uploads the chosen files one after the other, skipping (and reporting) the ones that can't be used. */
  async onFilesSelected(files: FileList | null): Promise<void> {
    const chosen = Array.from(files ?? []);
    if (chosen.length === 0) return;

    this.uploading.set(true);
    let added = 0;
    for (const file of chosen) {
      const name = file.name || this.ls.t().meme_alt;
      if (!file.type.startsWith('image/') || /hei[cf]/i.test(file.type)) {
        this.showError(`${this.ls.translate('meme_upload_failed', { name })}: ${this.ls.t().product_picture_type}`);
        continue;
      }
      if (file.size > MAX_MEME_BYTES) {
        this.showError(`${this.ls.translate('meme_upload_failed', { name })}: ${this.ls.t().product_picture_too_large}`);
        continue;
      }
      const meme = await this.upload(file, name);
      if (meme) {
        this.memes.update(list => [meme, ...list]);
        added++;
      }
    }
    this.uploading.set(false);

    if (added > 0) {
      const detail = added === 1 ? this.ls.t().meme_added : this.ls.translate('memes_added', { count: added });
      this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail });
    }
  }

  private upload(file: File, name: string): Promise<LiveDisplayMemeDto | null> {
    return new Promise(resolve => {
      this.memeService.add(file).subscribe({
        next: meme => resolve(meme),
        error: (err: unknown) => {
          const reason = err instanceof HttpErrorResponse && err.status === 400 && typeof err.error === 'string' ? `: ${err.error}` : '';
          this.showError(this.ls.translate('meme_upload_failed', { name }) + reason);
          resolve(null);
        }
      });
    });
  }

  confirmDelete(meme: LiveDisplayMemeDto): void {
    this.confirmationService.confirm({
      header: this.ls.t().delete_meme,
      message: this.ls.t().delete_meme_confirm,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: this.ls.t().delete,
      rejectLabel: this.ls.t().cancel,
      acceptButtonStyleClass: 'p-button-danger',
      rejectButtonStyleClass: 'p-button-text',
      accept: () => this.delete(meme)
    });
  }

  private delete(meme: LiveDisplayMemeDto): void {
    this.deletingId.set(meme.id);
    this.memeService.delete(meme.id).subscribe({
      next: () => {
        this.memes.update(list => list.filter(m => m.id !== meme.id));
        this.deletingId.set(null);
        this.messageService.add({ severity: 'success', summary: this.ls.t().success, detail: this.ls.t().meme_deleted });
      },
      error: () => {
        this.deletingId.set(null);
        this.showError(this.ls.t().meme_delete_failed);
      }
    });
  }

  private showError(detail: string): void {
    this.messageService.add({ severity: 'error', summary: this.ls.t().error, detail });
  }
}
