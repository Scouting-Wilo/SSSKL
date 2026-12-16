import { assignMemes } from './live-display.component';

describe('assignMemes', () => {
  const slides = (count: number) =>
    Array.from({ length: count * 2 }, (_, i) => ({ type: i % 2 === 0 ? ('product' as const) : ('between' as const), index: i, meme: undefined as string | undefined }));

  it('only gives in-between slides a meme, and repeats none before every meme had a turn', () => {
    const result = assignMemes(slides(3), ['a', 'b', 'c']);

    expect(result.filter((s) => s.type === 'product').every((s) => s.meme === undefined)).toBe(true);
    const memes = result.filter((s) => s.type === 'between').map((s) => s.meme);
    expect([...memes].sort()).toEqual(['a', 'b', 'c']);
  });

  it('starts a new pass when there are more slides than memes', () => {
    const memes = assignMemes(slides(5), ['a', 'b']).filter((s) => s.type === 'between').map((s) => s.meme);

    expect(memes).toHaveLength(5);
    expect(memes.every((m) => m === 'a' || m === 'b')).toBe(true);
    expect(new Set(memes.slice(0, 2)).size).toBe(2);
    expect(new Set(memes.slice(2, 4)).size).toBe(2);
  });

  it('clears the memes when none are configured', () => {
    const withMemes = assignMemes(slides(2), ['a']);

    expect(assignMemes(withMemes, []).every((s) => s.meme === undefined)).toBe(true);
  });
});
