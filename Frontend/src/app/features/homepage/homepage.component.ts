import { Component, ChangeDetectionStrategy } from '@angular/core';
import { CardModule } from '@openng/optimus-ui/card';
import { BrandingComponent } from '../../shared/components/branding/branding.component';
import { NgOptimizedImage } from '@angular/common';
import { StoreBadgeComponent } from '../../shared/components/store-badge/store-badge.component';

@Component({
  selector: 'app-homepage',
  standalone: true,
  imports: [CardModule, BrandingComponent, NgOptimizedImage, StoreBadgeComponent],
  template: `
    <div class="flex justify-center items-center h-full sm:mt-10">
      <p-card class="max-w-2xl w-full bg-surface-50 border border-surface-200 dark:bg-surface-900 dark:border-surface-800">
        <div class="flex flex-col items-center gap-6">
          <img
            ngSrc="/logo.svg"
            alt="SSSKL Logo"
            width="144"
            height="144"
            priority
            class="rounded-xl shadow-lg"
          />
          <div class="flex flex-col items-center justify-center text-center min-h-36">
            <app-branding class="scale-150 origin-center mb-4" />
            <p class="m-0 text-muted-color">
              Made with ❤️ by
              <a
                href="https://ricardotill.nl"
                target="_blank"
                class="font-medium hover:underline text-primary"
                >Ricardo Tillemans</a
              >
            </p>
            
            <!-- The App Store or Google Play badge, whichever fits the device (none on desktop) -->
            <app-store-badge class="block mt-6 empty:hidden" />

            <div class="mt-8">
              <a 
                [href]="sourceUrl"
                target="_blank" 
                class="inline-flex items-center gap-2 px-4 py-2 text-sm font-medium bg-surface-100 dark:bg-surface-800 text-surface-700 dark:text-surface-300 rounded-full hover:bg-surface-200 dark:hover:bg-surface-700 transition-colors shadow-sm ring-1 ring-surface-200 dark:ring-surface-700 hover:ring-primary/50"
              >
                <i class="pi pi-github text-lg"></i>
                View on GitHub
              </a>
            </div>
          </div>
        </div>

        <div class="mt-12 pt-6 border-t border-surface-border">
          <p class="text-sm leading-relaxed text-muted-color">
            SSSKL is vrije software: je mag het gebruiken, aanpassen en delen onder de
            <a
              href="https://www.gnu.org/licenses/agpl-3.0.html"
              target="_blank"
              rel="noopener"
              class="font-medium hover:underline text-primary"
              >GNU AGPL-3.0</a
            >. De broncode staat op
            <a
              [href]="sourceUrl"
              target="_blank"
              rel="noopener"
              class="font-medium hover:underline text-primary"
              >GitHub</a
            >, net als de
            <a
              [href]="noticesUrl"
              target="_blank"
              rel="noopener"
              class="font-medium hover:underline text-primary"
              >licenties van gebruikte software</a
            >.
          </p>

          <p class="text-sm leading-relaxed text-muted-color mb-0">
            Wil je jouw account verwijderen? Log dan in, open het menu, open Accountbeheer, ga naar
            het kopje Persoonlijke data en bevestig dat je jouw account wilt verwijderen. Kan je
            niet meer inloggen? Stuur dan een mail naar
            <a href="mailto:me@ricardotill.nl" class="font-medium hover:underline text-primary"
              >me@ricardotill.nl</a
            >
          </p>
        </div>
      </p-card>
    </div>
  `,
  styles: `
    :host {
      display: block;
      height: 100%;
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export default class HomepageComponent {
  // AGPL section 13: users of the site can get its source. A fork that runs a modified version points these at its
  // own repository.
  protected readonly sourceUrl = SOURCE_CODE_URL;
  protected readonly noticesUrl = `${SOURCE_CODE_URL}/blob/master/THIRD-PARTY-NOTICES.md`;
}

export const SOURCE_CODE_URL = 'https://github.com/Scouting-Wilo/SSSKL';
