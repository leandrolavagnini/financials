import { CategoryShare } from './summary';

export const PALETTE = {
  light: ['#257de0', '#f47230', '#00b894', '#f2a600', '#ee7fac', '#008a17', '#6a4ce2', '#ec4647'],
  dark: ['#338ced', '#e76624', '#00a888', '#d28e05', '#e24d8b', '#0aac23', '#9887ef', '#eb6263'],
};

export const OTHERS = { light: '#7d8b91', dark: '#8a989e' };

export const SURFACE = { light: '#f7f9fa', dark: '#0f1619' };

export type Mode = keyof typeof PALETTE;

export interface Slice {
  label: string;
  value: number;
  color: string;
}

export function colorOf(share: CategoryShare, mode: Mode): string {
  return PALETTE[mode][share.slot] ?? OTHERS[mode];
}

export function toSlices(shares: CategoryShare[], mode: Mode): Slice[] {
  const named = shares.filter((share) => share.slot < PALETTE[mode].length);
  const slices = named.map((share) => ({
    label: share.name,
    value: share.total,
    color: colorOf(share, mode),
  }));
  const rest = shares
    .filter((share) => !named.includes(share))
    .reduce((total, share) => total + share.total, 0);

  return rest > 0
    ? [...slices, { label: 'Demais categorias', value: rest, color: OTHERS[mode] }]
    : slices;
}
