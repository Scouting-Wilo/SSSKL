import { TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { provideRouter } from '@angular/router';
import HomepageComponent, { SOURCE_CODE_URL } from './homepage.component';
import { AuthService } from '../../core/auth/auth.service';
import { AppVersionService } from '../../core/services/app-version.service';

describe('HomepageComponent (rendered)', () => {
  function render(): HTMLElement {
    TestBed.configureTestingModule({
      imports: [HomepageComponent],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: { isAuthenticated: signal(false) } },
        { provide: AppVersionService, useValue: { version: signal('1.0.0') } },
      ],
    });
    const fixture = TestBed.createComponent(HomepageComponent);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('links to the source code and the third-party licenses (AGPL section 13)', () => {
    const element = render();
    const hrefs = Array.from(element.querySelectorAll('a')).map((a) => a.getAttribute('href'));

    expect(element.textContent).toContain('GNU AGPL-3.0');
    expect(hrefs).toContain(SOURCE_CODE_URL);
    expect(hrefs).toContain(`${SOURCE_CODE_URL}/blob/master/THIRD-PARTY-NOTICES.md`);
    expect(hrefs).toContain('https://www.gnu.org/licenses/agpl-3.0.html');
  });
});
