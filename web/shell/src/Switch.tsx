// components.switch of DESIGN.md: a pill with a knob. It never stands alone: the row has the word beside it.
export function Switch({ on }: { on: boolean }) {
  return <span className={on ? 'switch switch--on' : 'switch'} aria-hidden="true" />;
}
