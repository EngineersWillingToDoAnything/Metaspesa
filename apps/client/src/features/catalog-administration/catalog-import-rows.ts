import type { RegistrationResult } from '@/infrastructure/rest-catalog-administration';

export type ImportEntity = 'market' | 'brand';

export type ImportRowStatus =
  | 'unsent'
  | 'sending'
  | 'invalid'
  | 'created'
  | 'duplicate'
  | 'rejected'
  | 'unknown'
  | 'denied';

export type ImportRow = {
  confirmedOnRetry?: boolean;
  detail?: string;
  logoUrl?: string;
  name: string;
  position: number;
  status: ImportRowStatus;
};

export type ImportPause = {
  reason: 'access' | 'connection' | 'server';
  uncertain: boolean;
};

const duplicateDetails = {
  brand: {
    existing: 'Existing brand kept.',
    retried: 'Confirmed on retry.',
  },
  market: {
    existing: 'Existing market and logo kept.',
    retried: 'Confirmed on retry. Existing logo kept.',
  },
};

export function resolveImportRow(
  entity: ImportEntity,
  row: ImportRow,
  result: RegistrationResult,
): { pause?: ImportPause; row: ImportRow } {
  if (result.kind === 'created') {
    return {
      row: {
        ...row,
        detail: row.logoUrl ? 'Logo saved' : undefined,
        status: 'created',
      },
    };
  }
  if (result.kind === 'duplicate') {
    const confirmedOnRetry = row.status === 'unknown';
    const detail =
      duplicateDetails[entity][confirmedOnRetry ? 'retried' : 'existing'];
    return { row: { ...row, confirmedOnRetry, detail, status: 'duplicate' } };
  }
  const { message, reason } = result;
  if (reason === 'rejected') {
    return { row: { ...row, detail: message, status: 'rejected' } };
  }

  const denied = reason === 'access' && row.status !== 'unknown';
  const detail = denied
    ? 'Restore admin access before retrying.'
    : 'The request was sent. No result was received.';
  return {
    pause: { reason, uncertain: !denied },
    row: { ...row, detail, status: denied ? 'denied' : 'unknown' },
  };
}

export function previewRow(
  entity: ImportEntity,
  value: unknown,
  index: number,
): ImportRow {
  const position = index + 1;
  if (!value || typeof value !== 'object' || Array.isArray(value)) {
    return {
      detail: 'Use a JSON object for this row.',
      name: '',
      position,
      status: 'invalid',
    };
  }

  const name =
    'name' in value && typeof value.name === 'string' ? value.name.trim() : '';
  if (!name) {
    return { detail: 'A name is required.', name, position, status: 'invalid' };
  }

  const logo =
    entity === 'market' && 'logoUrl' in value ? value.logoUrl : undefined;
  if (logo !== undefined && logo !== null) {
    const logoUrl = typeof logo === 'string' ? logo.trim() : '';
    if (!logoUrl || !URL.canParse(logoUrl)) {
      return {
        detail:
          'Use an absolute URL, such as an https:// URL, or omit the logo.',
        name,
        position,
        status: 'invalid',
      };
    }
    return { logoUrl, name, position, status: 'unsent' };
  }
  return { name, position, status: 'unsent' };
}

export function isRegistrationOutcome(status: ImportRowStatus) {
  return (
    status === 'created' || status === 'duplicate' || status === 'rejected'
  );
}

export const rowLabels = {
  created: 'Created',
  denied: 'Access denied',
  duplicate: 'Already registered',
  invalid: 'Invalid',
  rejected: 'Rejected',
  sending: 'Sending…',
  unknown: 'Unknown',
  unsent: 'Unsent',
} satisfies Record<ImportRowStatus, string>;

const totalsLabels = {
  created: 'created',
  denied: 'denied',
  duplicate: 'already registered',
  invalid: 'invalid',
  rejected: 'rejected',
  sending: 'sending',
  unknown: 'unknown',
  unsent: 'unsent',
} satisfies Record<ImportRowStatus, string>;

export function importTotals(rows: ImportRow[]) {
  const counts = {
    created: 0,
    denied: 0,
    duplicate: 0,
    invalid: 0,
    rejected: 0,
    sending: 0,
    unknown: 0,
    unsent: 0,
  };
  for (const { status } of rows) counts[status]++;
  const totals = (
    [
      'created',
      'duplicate',
      'rejected',
      'invalid',
      'unknown',
      'denied',
      'sending',
      'unsent',
    ] as const
  ).flatMap(status =>
    counts[status] ? [`${counts[status]} ${totalsLabels[status]}`] : [],
  );
  return {
    processed: counts.created + counts.duplicate + counts.rejected,
    summary: totals.join(' · '),
    valid: rows.length - counts.invalid,
  };
}
