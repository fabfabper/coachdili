import { toZonedDateTime } from './timeZone';

export interface TimedItem {
  id: string;
  /** ISO instants. */
  start: string;
  end: string;
}

export interface PlacedItem<T extends TimedItem> {
  item: T;
  /** Wall-clock minutes from midnight in the time zone, clipped to the day (0–1440). */
  startMinute: number;
  endMinute: number;
  /** Side-by-side position among overlapping items. */
  column: number;
  columns: number;
}

const MINUTES_PER_DAY = 24 * 60;
// Keeps very short (or DST-squashed) items visible.
const MIN_DURATION = 15;

function minutesOf(time: string): number {
  const [hours = 0, minutes = 0] = time.split(':').map(Number);
  return hours * 60 + minutes;
}

/**
 * Places the items that touch `day` (`yyyy-MM-dd`) on a wall-clock time axis of that day in `timeZone`.
 * Items crossing midnight are clipped; overlapping items get side-by-side columns (greedy, per overlap cluster).
 */
export function layoutDay<T extends TimedItem>(
  items: readonly T[],
  day: string,
  timeZone: string,
): PlacedItem<T>[] {
  const placed = items
    .map((item) => {
      const start = toZonedDateTime(item.start, timeZone);
      const end = toZonedDateTime(item.end, timeZone);
      if (
        start.date > day ||
        end.date < day ||
        (end.date === day && end.time === '00:00' && start.date < day)
      ) {
        return undefined;
      }
      const startMinute = start.date < day ? 0 : minutesOf(start.time);
      const endMinute = end.date > day ? MINUTES_PER_DAY : minutesOf(end.time);
      return {
        item,
        startMinute,
        endMinute: Math.min(MINUTES_PER_DAY, Math.max(endMinute, startMinute + MIN_DURATION)),
        column: 0,
        columns: 1,
      };
    })
    .filter((entry): entry is PlacedItem<T> => entry !== undefined)
    .sort((a, b) => a.startMinute - b.startMinute || b.endMinute - a.endMinute);

  let cluster: PlacedItem<T>[] = [];
  let columnEnds: number[] = [];
  let clusterEnd = -1;
  const closeCluster = () => {
    for (const entry of cluster) entry.columns = columnEnds.length;
    cluster = [];
    columnEnds = [];
  };
  for (const entry of placed) {
    if (entry.startMinute >= clusterEnd) closeCluster();
    const free = columnEnds.findIndex((end) => end <= entry.startMinute);
    entry.column = free === -1 ? columnEnds.length : free;
    columnEnds[entry.column] = entry.endMinute;
    cluster.push(entry);
    clusterEnd = Math.max(clusterEnd, entry.endMinute);
  }
  closeCluster();
  return placed;
}

/** Whole hours to show: at least `from`–`to`, widened to fit every placed item. */
export function visibleHours(
  placed: readonly Pick<PlacedItem<TimedItem>, 'startMinute' | 'endMinute'>[],
  defaults: { from: number; to: number },
): { from: number; to: number } {
  let { from, to } = defaults;
  for (const entry of placed) {
    from = Math.min(from, Math.floor(entry.startMinute / 60));
    to = Math.max(to, Math.ceil(entry.endMinute / 60));
  }
  return { from, to };
}
