import { Injectable, inject } from '@angular/core';
import { AuthService, OwnerConfirmation } from '../../../core/auth/auth.service';
import { Observable, from, of, throwError } from 'rxjs';
import { catchError, switchMap } from 'rxjs/operators';

@Injectable({
  providedIn: 'root'
})
export class WebAuthnService {
  private authService = inject(AuthService);

  /**
   * Converts a Base64URL string to a Uint8Array.
   */
  public base64urlToBuffer(base64url: string): Uint8Array {
    const base64 = base64url.replaceAll('-', '+').replaceAll('_', '/');
    const binary = atob(base64);
    const bytes = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) {
      bytes[i] = binary.codePointAt(i)!;
    }
    return bytes;
  }

  /**
   * Converts an ArrayBuffer to a Base64URL string.
   */
  public bufferToBase64url(buffer: ArrayBuffer): string {
    const bytes = new Uint8Array(buffer);
    let binary = '';
    for (let i = 0; i < bytes.byteLength; i++) {
      binary += String.fromCodePoint(bytes[i]);
    }
    return btoa(binary).replaceAll('+', '-').replaceAll('/', '_').replaceAll('=', '');
  }

  /**
   * Initiates the Passkey registration flow. The API only starts it once the owner is confirmed (`confirmation`).
   */
  public register(confirmation: OwnerConfirmation, name?: string): Observable<any> {
    return this.authService.getPasskeyCreationOptions(confirmation).pipe(
      switchMap((options: any) => {
        // Handle both wrapped (FIDO2-Net-Lib) and unwrapped (.NET 10 Identity) options
        const publicKey = options.publicKey || options;

        const credentialOptions: PublicKeyCredentialCreationOptions = {
          ...publicKey,
          challenge: this.base64urlToBuffer(publicKey.challenge),
          user: {
            ...publicKey.user,
            id: this.base64urlToBuffer(publicKey.user.id)
          },
          excludeCredentials: publicKey.excludeCredentials?.map((cred: any) => ({
            ...cred,
            id: this.base64urlToBuffer(cred.id)
          }))
        };

        return from(navigator.credentials.create({ publicKey: credentialOptions })).pipe(
          switchMap((credential: any) => {
            if (!credential) {
              return throwError(() => new Error('Passkey registration cancelled or failed.'));
            }

            const response = credential.response;
            const credentialData = {
              id: credential.id,
              type: credential.type,
              clientExtensionResults: credential.getClientExtensionResults(),
              response: {
                attestationObject: this.bufferToBase64url(response.attestationObject),
                clientDataJSON: this.bufferToBase64url(response.clientDataJSON),
                transports: credential.getTransports ? credential.getTransports() : []
              },
              authenticatorAttachment: (credential as any).authenticatorAttachment || null
            };
            return this.authService.registerPasskey(credentialData, name);
          }),
          catchError(err => {
            console.error('Passkey creation error:', err);
            return throwError(() => err);
          })
        );
      })
    );
  }

  /**
   * Initiates the Passkey login flow. Without a user name the browser offers every passkey it has for this
   * site and the API finds the user from the chosen one.
   */
  public login(userName?: string): Observable<any> {
    return this.authenticate(userName);
  }

  /**
   * Whether the browser can offer passkeys in the autofill of an `autocomplete="... webauthn"` field
   * ("conditional mediation").
   */
  public async isAutofillAvailable(): Promise<boolean> {
    const credential = (globalThis as { PublicKeyCredential?: { isConditionalMediationAvailable?: () => Promise<boolean> } })
      .PublicKeyCredential;
    if (typeof credential?.isConditionalMediationAvailable !== 'function') {
      return false;
    }
    try {
      return await credential.isConditionalMediationAvailable();
    } catch {
      return false;
    }
  }

  /**
   * Passkey autofill: waits (without a dialog) until the user picks a passkey from the autofill of the
   * user name field, then signs in with it. Only one passkey request can be pending, so abort it via `signal`
   * before starting another login.
   */
  public loginWithAutofill(signal: AbortSignal): Observable<any> {
    return this.authenticate(undefined, signal);
  }

  private authenticate(userName?: string, signal?: AbortSignal): Observable<any> {
    return this.assert(userName, signal).pipe(switchMap(assertion => this.authService.loginWithPasskey(assertion)));
  }

  /**
   * Asks the browser for a passkey of the signed-in user and returns the assertion without signing in, to confirm
   * a sensitive change (turning 2FA off, adding a passkey); the API checks that the passkey belongs to the user.
   */
  public confirmWithPasskey(): Observable<any> {
    return this.assert();
  }

  private assert(userName?: string, signal?: AbortSignal): Observable<any> {
    return this.authService.getPasskeyRequestOptions(userName).pipe(
      switchMap((options: any) => {
        // Handle both wrapped (FIDO2-Net-Lib) and unwrapped (.NET 10 Identity) options
        const publicKey = options.publicKey || options;

        const credentialOptions: PublicKeyCredentialRequestOptions = {
          ...publicKey,
          challenge: this.base64urlToBuffer(publicKey.challenge),
          allowCredentials: publicKey.allowCredentials?.map((cred: any) => ({
            ...cred,
            id: this.base64urlToBuffer(cred.id)
          }))
        };

        const request: CredentialRequestOptions = signal
          ? { publicKey: credentialOptions, mediation: 'conditional', signal }
          : { publicKey: credentialOptions };

        return from(navigator.credentials.get(request)).pipe(
          switchMap((credential: any) => {
            if (!credential) {
              return throwError(() => new Error('Passkey login cancelled or failed.'));
            }

            const response = credential.response as AuthenticatorAssertionResponse;
            const assertionData = {
              id: credential.id,
              type: credential.type,
              clientExtensionResults: credential.getClientExtensionResults(),
              response: {
                authenticatorData: this.bufferToBase64url(response.authenticatorData),
                clientDataJSON: this.bufferToBase64url(response.clientDataJSON),
                signature: this.bufferToBase64url(response.signature),
                userHandle: response.userHandle ? this.bufferToBase64url(response.userHandle) : null
              },
              authenticatorAttachment: (credential as any).authenticatorAttachment || null
            };
            return of(assertionData);
          }),
          catchError(err => {
            if (err?.name !== 'AbortError') {
              console.error('Passkey assertion error:', err);
            }
            return throwError(() => err);
          })
        );
      })
    );
  }

  private boxAttestation(attestation: PublicKeyCredential): any {
    const response = attestation.response as AuthenticatorAttestationResponse;
    return {
      id: attestation.id,
      rawId: this.bufferToBase64url(attestation.rawId),
      type: attestation.type,
      response: {
        attestationObject: this.bufferToBase64url(response.attestationObject),
        clientDataJSON: this.bufferToBase64url(response.clientDataJSON),
        transports: response.getTransports ? response.getTransports() : []
      },
      authenticatorAttachment: attestation.authenticatorAttachment
    };
  }

  private boxAssertion(assertion: PublicKeyCredential): any {
    const response = assertion.response as AuthenticatorAssertionResponse;
    return {
      id: assertion.id,
      rawId: this.bufferToBase64url(assertion.rawId),
      type: assertion.type,
      response: {
        authenticatorData: this.bufferToBase64url(response.authenticatorData),
        clientDataJSON: this.bufferToBase64url(response.clientDataJSON),
        signature: this.bufferToBase64url(response.signature),
        userHandle: response.userHandle ? this.bufferToBase64url(response.userHandle) : null
      },
      authenticatorAttachment: assertion.authenticatorAttachment
    };
  }
}
