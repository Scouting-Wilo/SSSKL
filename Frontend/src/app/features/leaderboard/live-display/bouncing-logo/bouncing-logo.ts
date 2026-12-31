/** Where the bouncing logo is and where it is heading, in pixels and pixels per second. */
export interface BounceState {
  x: number;
  y: number;
  vx: number;
  vy: number;
}

export interface BounceStep {
  state: BounceState;
  /** The logo hit at least one edge in this step (it changes colour). */
  bounced: boolean;
  /** It hit two edges at once: the corner everyone waits for. */
  corner: boolean;
}

/**
 * The colours the logo cycles through on every bounce, like the old DVD players' screensaver. Bright, so the logo
 * stands out on the live display's light and dark slides alike (it also has a drop shadow).
 */
export const RETRO_COLOURS: readonly string[] = [
  '#00A279',
  '#FF3FA4',
  '#00E5FF',
  '#FFE600',
  '#FF7A00',
  '#B388FF',
  '#7CFF4F',
];

/** Speed as a share of the shorter side of the screen per second, so phones and big TVs look the same. */
export const BOUNCE_SPEED = 0.12;

/** The next colour after `current`, never the same one twice in a row. */
export function nextColourIndex(current: number, colours: number = RETRO_COLOURS.length): number {
  return (current + 1) % colours;
}

/**
 * Moves the logo `seconds` further inside an area of `areaWidth` x `areaHeight` and bounces it off the edges.
 * A logo bigger than the area stays at 0 on that axis.
 */
export function stepBounce(
  state: BounceState,
  seconds: number,
  areaWidth: number,
  areaHeight: number,
  logoWidth: number,
  logoHeight: number,
): BounceStep {
  const x = bounceAxis(state.x, state.vx, seconds, areaWidth - logoWidth);
  const y = bounceAxis(state.y, state.vy, seconds, areaHeight - logoHeight);
  return {
    state: { x: x.position, y: y.position, vx: x.velocity, vy: y.velocity },
    bounced: x.hit || y.hit,
    corner: x.hit && y.hit,
  };
}

function bounceAxis(position: number, velocity: number, seconds: number, max: number) {
  if (max <= 0) {
    return { position: 0, velocity, hit: false };
  }
  let next = position + velocity * seconds;
  if (next <= 0) {
    return { position: Math.min(-next, max), velocity: Math.abs(velocity), hit: true };
  }
  if (next >= max) {
    next = Math.max(2 * max - next, 0);
    return { position: next, velocity: -Math.abs(velocity), hit: true };
  }
  return { position: next, velocity, hit: false };
}

/** A random start somewhere in the area, heading diagonally (45°) in a random direction. */
export function randomStart(
  areaWidth: number,
  areaHeight: number,
  logoWidth: number,
  logoHeight: number,
  random: () => number = Math.random,
): BounceState {
  const speed = BOUNCE_SPEED * Math.min(areaWidth, areaHeight);
  return {
    x: Math.max(areaWidth - logoWidth, 0) * random(),
    y: Math.max(areaHeight - logoHeight, 0) * random(),
    vx: random() < 0.5 ? -speed : speed,
    vy: random() < 0.5 ? -speed : speed,
  };
}

/** Keeps the direction but sets the speed for the current area (after a resize or rotation). */
export function withSpeed(state: BounceState, areaWidth: number, areaHeight: number): BounceState {
  const speed = BOUNCE_SPEED * Math.min(areaWidth, areaHeight);
  return { ...state, vx: Math.sign(state.vx || 1) * speed, vy: Math.sign(state.vy || 1) * speed };
}
