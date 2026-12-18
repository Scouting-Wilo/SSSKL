import { vi } from 'vitest';
import { renderShareImage, shareFileName, SHARE_IMAGE_HEIGHT, SHARE_IMAGE_WIDTH } from './share-image';

describe('renderShareImage', () => {
  const texts = {
    kicker: 'SSSKL jaaroverzicht', title: 'Mijn 2026', name: 'Sanne',
    stats: [{ label: 'Producten', value: '120' }, { label: 'Favoriet', value: 'Een hele lange productnaam die niet past' }],
    footer: 'ssskl.example',
  };

  afterEach(() => vi.restoreAllMocks());

  it('resolves null without a canvas context', async () => {
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);
    expect(await renderShareImage(texts, 'sans-serif')).toBeNull();
  });

  it('draws the texts and resolves the PNG', async () => {
    const fillText = vi.fn();
    const ctx = new Proxy({ fillText, measureText: (text: string) => ({ width: text.length * 30 }), createLinearGradient: () => ({ addColorStop: vi.fn() }) } as Record<string, unknown>, {
      get: (target, key: string) => key in target ? target[key] : vi.fn(),
      set: () => true,
    });
    vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(ctx as unknown as CanvasRenderingContext2D);
    const png = new Blob(['png'], { type: 'image/png' });
    vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation(function (this: HTMLCanvasElement, callback: BlobCallback) {
      expect(this.width).toBe(SHARE_IMAGE_WIDTH);
      expect(this.height).toBe(SHARE_IMAGE_HEIGHT);
      callback(png);
    });

    expect(await renderShareImage(texts, 'sans-serif')).toBe(png);
    const drawn = fillText.mock.calls.map(call => call[0] as string);
    expect(drawn).toContain('SSSKL JAAROVERZICHT');
    expect(drawn).toContain('Mijn 2026');
    expect(drawn).toContain('120');
    // Too wide for its tile: cut with an ellipsis.
    expect(drawn.some(text => text.endsWith('…'))).toBe(true);
  });

  it('names the file after the year', () => {
    expect(shareFileName({ year: 2026 })).toBe('ssskl-jaaroverzicht-2026.png');
  });
});
