const paths = {
  back: 'M20 12H4m7-7-7 7 7 7',
  check: 'm4 12 5 5L20 6',
  checkout: 'M2 4h3l3 12h11l3-9H6M10 20h-1M19 20h-1',
  edit: 'M15 5l4 4M4 20l5-1L21 7l-4-4L5 15z',
  items: 'M8 6h12M8 12h12M8 18h12M4 6h.01M4 12h.01M4 18h.01',
  list: 'M3 10l9-7 9 7v11h-7v-6h-4v6H3z',
  lock: 'M5 10h14v11H5zM8 10V7a4 4 0 0 1 8 0v3',
  minus: 'M5 12h14',
  plus: 'M5 12h14M12 5v14',
  trash: 'M3 6h18M9 6V3h6v3M5 6l1 15h12l1-15M10 10v7M14 10v7',
} as const;

export function ShoppingIcon({ kind }: Readonly<{ kind: keyof typeof paths }>) {
  return (
    <svg
      aria-hidden="true"
      fill="none"
      stroke="currentColor"
      strokeLinecap="round"
      strokeLinejoin="round"
      strokeWidth="1.7"
      viewBox="0 0 24 24"
      width="21"
      height="21"
    >
      <path d={paths[kind]} />
    </svg>
  );
}
