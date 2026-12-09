export const Sparkline = ({ orange = false }: { orange?: boolean }) => (
  <svg className="sparkline" viewBox="0 0 120 42" preserveAspectRatio="none">
    <path d="M1 35 C15 31,19 32,29 24 S45 31,57 19 S72 21,82 13 S97 19,119 4" fill="none" stroke={orange ? "#FF5F00" : "#315845"} strokeWidth="2.2" />
  </svg>
);

