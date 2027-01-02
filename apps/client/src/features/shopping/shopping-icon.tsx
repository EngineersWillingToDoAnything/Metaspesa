const paths = {
  back: 'M20 12H4m7-7-7 7 7 7',
  bag: 'M5 8h14l2 13H3L5 8zM9 10V6a3 3 0 0 1 6 0v4',
  cart: 'M2 4h3l3 12h11l3-9H6M10 20h-1M19 20h-1',
  check: 'm4 12 5 5L20 6',
  checkout: 'M2 4h3l3 12h11l3-9H6M10 20h-1M19 20h-1',
  edit: 'M15 5l4 4M4 20l5-1L21 7l-4-4L5 15z',
  home: 'M3 10l9-7 9 7v11h-7v-6h-4v6H3z',
  items: 'M8 6h12M8 12h12M8 18h12M4 6h.01M4 12h.01M4 18h.01',
  lock: 'M5 10h14v11H5zM8 10V7a4 4 0 0 1 8 0v3',
  mail: 'M3 5h18v14H3z M3 6l9 7 9-7',
  minus: 'M5 12h14',
  pin: 'M20 10c0 6-8 11-8 11S4 16 4 10a8 8 0 1 1 16 0zM15 10a3 3 0 1 0-6 0 3 3 0 0 0 6 0z',
  plus: 'M5 12h14M12 5v14',
  share: 'M10 14l4-4M7 11l-2 2a4 4 0 0 0 6 6l2-2M11 7l2-2a4 4 0 0 1 6 6l-2 2',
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
