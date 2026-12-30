import { type CSSProperties, type KeyboardEvent, type PointerEvent, type ReactNode, useRef, useState } from 'react';
import { readSetting, saveSetting } from '../settings';
import { t } from '../texts';

const limits = { start: { min: 180, max: 480, usual: 230 }, end: { min: 240, max: 720, usual: 270 } };
type Side = keyof typeof limits;

/** The three parts of the editor. The user can change the width of the outer ones, and the browser remembers it. */
export function Columns({ start, end, children }: { start: ReactNode; end: ReactNode; children: ReactNode }) {
  const [widths, setWidths] = useState(() => ({ start: savedWidth('start'), end: savedWidth('end') }));
  const set = (side: Side, width: number | null) => {
    const { min, max } = limits[side];
    const next = width === null ? null : Math.round(Math.max(min, Math.min(max, width)));
    setWidths((current) => ({ ...current, [side]: next }));
    saveSetting(`width.${side}`, next);
  };
  const style = Object.fromEntries(
    Object.entries(widths).flatMap(([side, width]) => (width === null ? [] : [[`--${side}`, `${width}px`]])),
  ) as CSSProperties;
  return (
    <div className="columns" style={style}>
      {start}
      <Divider side="start" width={widths.start} onWidth={(width) => set('start', width)} />
      {children}
      <Divider side="end" width={widths.end} onWidth={(width) => set('end', width)} />
      {end}
    </div>
  );
}

const savedWidth = (side: Side) => {
  const { min, max } = limits[side];
  return readSetting<number>(`width.${side}`, (value) => typeof value === 'number' && value >= min && value <= max);
};

function Divider({ side, width, onWidth }: { side: Side; width: number | null; onWidth: (width: number | null) => void }) {
  const { min, max, usual } = limits[side];
  const line = useRef<HTMLDivElement>(null);
  const drag = useRef<{ x: number; width: number } | null>(null);
  const direction = side === 'start' ? 1 : -1;
  /** The width on the screen can be smaller than the chosen one, in a small window. */
  const current = () => {
    const panel = side === 'start' ? line.current?.previousElementSibling : line.current?.nextElementSibling;
    return panel?.getBoundingClientRect().width || width || usual;
  };
  const onKeyDown = (event: KeyboardEvent) => {
    const next = {
      ArrowLeft: () => current() - 16 * direction,
      ArrowRight: () => current() + 16 * direction,
      Home: () => min,
      End: () => max,
      Enter: () => null,
    }[event.key];
    if (next) {
      event.preventDefault();
      onWidth(next());
    }
  };
  return (
    <div
      ref={line} className="divider" role="separator" tabIndex={0} aria-orientation="vertical" aria-label={t(`panels.${side}`)}
      aria-valuemin={min} aria-valuemax={max} aria-valuenow={width ?? usual} title={t('panels.hint')}
      onKeyDown={onKeyDown}
      onDoubleClick={() => onWidth(null)}
      onPointerDown={(event: PointerEvent) => {
        event.currentTarget.setPointerCapture(event.pointerId);
        drag.current = { x: event.clientX, width: current() };
      }}
      onPointerMove={(event: PointerEvent) => {
        if (drag.current && event.clientX !== drag.current.x) {
          onWidth(drag.current.width + (event.clientX - drag.current.x) * direction);
        }
      }}
      onPointerUp={() => (drag.current = null)}
      onPointerCancel={() => (drag.current = null)}
    />
  );
}
