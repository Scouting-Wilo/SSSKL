import { YearInReviewDto } from '../../core/models/year-in-review.model';

/** The texts on the share image, already in Dutch and formatted. */
export interface ShareImageTexts {
  kicker: string;
  title: string;
  name: string;
  stats: { label: string; value: string }[];
  footer: string;
}

export const SHARE_IMAGE_WIDTH = 1080;
export const SHARE_IMAGE_HEIGHT = 1350;

/**
 * Draws the Jaaroverzicht's shareable picture (1080x1350, the 4:5 size Instagram and WhatsApp show whole) on a
 * canvas in the browser: the API's Docker images have no fonts to render text with. No product pictures, so the
 * canvas never becomes cross-origin tainted. Resolves null where canvas isn't available (tests, old browsers).
 */
export async function renderShareImage(texts: ShareImageTexts, fontFamily: string): Promise<Blob | null> {
  const canvas = document.createElement('canvas');
  canvas.width = SHARE_IMAGE_WIDTH;
  canvas.height = SHARE_IMAGE_HEIGHT;
  let ctx: CanvasRenderingContext2D | null = null;
  try {
    ctx = canvas.getContext('2d');
  } catch {
    ctx = null;
  }
  if (!ctx) return null;

  const w = SHARE_IMAGE_WIDTH;
  const h = SHARE_IMAGE_HEIGHT;
  const font = (weight: number, size: number) => `${weight} ${size}px ${fontFamily}`;

  const background = ctx.createLinearGradient(0, 0, w, h);
  background.addColorStop(0, '#022c22');
  background.addColorStop(0.55, '#065f46');
  background.addColorStop(1, '#047857');
  ctx.fillStyle = background;
  ctx.fillRect(0, 0, w, h);

  // Two soft circles for some depth.
  ctx.fillStyle = 'rgba(255,255,255,0.06)';
  ctx.beginPath();
  ctx.arc(w - 120, 160, 260, 0, Math.PI * 2);
  ctx.fill();
  ctx.beginPath();
  ctx.arc(80, h - 140, 200, 0, Math.PI * 2);
  ctx.fill();

  const left = 96;
  ctx.textBaseline = 'alphabetic';
  ctx.fillStyle = '#a7f3d0';
  ctx.font = font(700, 40);
  ctx.fillText(texts.kicker.toUpperCase(), left, 170);

  ctx.fillStyle = '#ffffff';
  ctx.font = font(800, 112);
  ctx.fillText(fit(ctx, texts.title, w - left * 2), left, 300);

  ctx.fillStyle = '#d1fae5';
  ctx.font = font(500, 48);
  ctx.fillText(fit(ctx, texts.name, w - left * 2), left, 376);

  // The numbers: a 2-column grid of tiles.
  const columns = 2;
  const gap = 32;
  const tileWidth = (w - left * 2 - gap) / columns;
  const tileHeight = 190;
  const top = 450;
  texts.stats.slice(0, 6).forEach((stat, index) => {
    const x = left + (index % columns) * (tileWidth + gap);
    const y = top + Math.floor(index / columns) * (tileHeight + gap);
    ctx.fillStyle = 'rgba(255,255,255,0.1)';
    roundedRect(ctx, x, y, tileWidth, tileHeight, 28);
    ctx.fill();
    ctx.fillStyle = '#a7f3d0';
    ctx.font = font(600, 32);
    ctx.fillText(fit(ctx, stat.label, tileWidth - 64), x + 32, y + 64);
    ctx.fillStyle = '#ffffff';
    ctx.font = font(800, 64);
    ctx.fillText(fit(ctx, stat.value, tileWidth - 64), x + 32, y + 150);
  });

  ctx.fillStyle = '#d1fae5';
  ctx.font = font(600, 36);
  ctx.fillText(texts.footer, left, h - 90);

  return new Promise(resolve => {
    try {
      canvas.toBlob(blob => resolve(blob), 'image/png');
    } catch {
      resolve(null);
    }
  });
}

/** Cuts a text with an ellipsis until it fits the width. */
function fit(ctx: CanvasRenderingContext2D, text: string, maxWidth: number): string {
  if (ctx.measureText(text).width <= maxWidth) return text;
  let cut = text;
  while (cut.length > 1 && ctx.measureText(`${cut}…`).width > maxWidth) cut = cut.slice(0, -1);
  return `${cut.trimEnd()}…`;
}

function roundedRect(ctx: CanvasRenderingContext2D, x: number, y: number, width: number, height: number, radius: number): void {
  ctx.beginPath();
  ctx.moveTo(x + radius, y);
  ctx.arcTo(x + width, y, x + width, y + height, radius);
  ctx.arcTo(x + width, y + height, x, y + height, radius);
  ctx.arcTo(x, y + height, x, y, radius);
  ctx.arcTo(x, y, x + width, y, radius);
  ctx.closePath();
}

/** The file name of the shared picture. */
export function shareFileName(review: Pick<YearInReviewDto, 'year'>): string {
  return `ssskl-jaaroverzicht-${review.year}.png`;
}
