import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, from, switchMap } from 'rxjs';
import { LiveDisplayMemeDto } from '../../../core/models/live-display-meme.model';
import { fileToBase64 } from '../../../shared/utils/file-to-base64';

/** The live display memes: anyone reads them (the live display), admins add and remove them. */
@Injectable({
  providedIn: 'root'
})
export class LiveDisplayMemeService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/v1/livedisplaymeme';

  getAll(): Observable<LiveDisplayMemeDto[]> {
    return this.http.get<LiveDisplayMemeDto[]>(this.baseUrl);
  }

  /** Sent as JSON base64 like the other image uploads (iOS PWAs can drop multipart bodies). */
  add(file: File): Observable<LiveDisplayMemeDto> {
    return from(fileToBase64(file)).pipe(
      switchMap(base64Content => this.http.post<LiveDisplayMemeDto>(this.baseUrl, {
        fileName: file.name || 'meme',
        contentType: file.type || 'application/octet-stream',
        base64Content
      }))
    );
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`);
  }
}
