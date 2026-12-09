import type { ReactNode } from "react";
export const Select = ({ value, onChange, children, label }: { value: string; onChange: (v: string) => void; children: ReactNode; label?: string }) => (
  <label className="select-wrap">
    {label && <span>{label}</span>}
    <select value={value} onChange={(e) => onChange(e.target.value)}>{children}</select>
  </label>
);

