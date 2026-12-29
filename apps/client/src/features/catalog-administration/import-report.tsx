import {
  importTotals,
  rowLabels,
  type ImportEntity,
  type ImportPause,
  type ImportRow,
} from './catalog-import-rows';

import styles from './catalog-administration.module.css';

const pauseTitles = {
  access: 'Access interrupted',
  connection: 'Connection lost',
  server: 'Server unavailable',
};

export type ImportPhase =
  | { kind: 'preview' | 'complete' }
  | { kind: 'running'; resuming: boolean }
  | (ImportPause & { kind: 'paused'; position: number });

function phaseTitle(phase: ImportPhase) {
  switch (phase.kind) {
    case 'preview':
      return 'File preview';
    case 'running':
      return phase.resuming ? 'Resuming…' : 'Importing…';
    case 'paused':
      return 'Import paused';
    case 'complete':
      return 'Import complete';
  }
}

function RowList({
  entity,
  preview,
  rows,
}: Readonly<{ entity: ImportEntity; preview: boolean; rows: ImportRow[] }>) {
  return (
    <ol className={styles.importRows}>
      {rows.map(({ detail, logoUrl, name, position, status }) => {
        const ready = preview && status === 'unsent';
        const description =
          ready && entity === 'market' ? (logoUrl ?? 'No logo') : detail;
        return (
          <li key={position}>
            <span className={styles.position}>{position}</span>
            <div>
              <strong>{name || 'Missing name'}</strong>
              {description ? <small>{description}</small> : null}
            </div>
            <span
              className={styles.rowTag}
              data-status={ready ? 'ready' : status}
            >
              {ready ? 'Ready' : rowLabels[status]}
            </span>
          </li>
        );
      })}
    </ol>
  );
}

export function ImportReport({
  entity,
  error,
  filename,
  onChangeFile,
  onRun,
  phase,
  rows,
}: Readonly<{
  entity: ImportEntity;
  error?: string;
  filename: string;
  onChangeFile: () => void;
  onRun: () => void;
  phase: ImportPhase;
  rows: ImportRow[];
}>) {
  const { processed, summary, valid } = importTotals(rows);
  const invalid = rows.length - valid;
  const invalidPosition =
    invalid === 1
      ? rows.find(row => row.status === 'invalid')?.position
      : undefined;
  const preview = phase.kind === 'preview';
  const title = phaseTitle(phase);
  const sending = rows.find(row => row.status === 'sending');
  const progressSummary = sending
    ? `Sending row ${sending.position} · ${sending.name}`
    : summary;
  const previewSummary = [
    `${valid} valid`,
    invalid ? `${invalid} invalid` : '',
    'Nothing sent',
  ]
    .filter(Boolean)
    .join(' · ');

  return (
    <>
      <section aria-label="Import report" className={styles.importReport}>
        <div className={styles.importFile}>
          <b>{filename}</b>
          <button
            className={styles.secondary}
            disabled={phase.kind === 'running'}
            onClick={onChangeFile}
            type="button"
          >
            Change file
          </button>
        </div>
        {error ? (
          <div className={styles.importIssue} role="alert">
            <strong>{error}</strong>
            <p>
              Choose an updated file and preview it again. Nothing was sent.
            </p>
          </div>
        ) : (
          <>
            <div className={styles.importPhase}>
              <h3>{title}</h3>
              {!preview && (
                <b>
                  {processed} / {valid}
                </b>
              )}
            </div>
            {!preview && (
              <progress
                aria-label="Rows processed"
                max={valid}
                value={processed}
              />
            )}
            <p aria-live="polite" className={styles.importCaption}>
              {preview ? previewSummary : progressSummary}
            </p>
            {phase.kind === 'paused' && (
              <output className={styles.importIssue}>
                <strong>{pauseTitles[phase.reason]}</strong>
                {phase.reason === 'access' && (
                  <span className={styles.issueDetails}>
                    Restore Catalog Admin access in another tab, then retry row{' '}
                    {phase.position}.
                  </span>
                )}
                {phase.uncertain ? (
                  <span className={styles.issueDetails}>
                    Row {phase.position} may have been saved. A retry can return
                    Already registered.
                  </span>
                ) : null}
              </output>
            )}
            {rows.length > 0 && (
              <RowList entity={entity} preview={preview} rows={rows} />
            )}
            {preview && valid > 0 ? (
              <>
                <p className={styles.importCaption}>
                  Valid rows will be sent one at a time in file order.
                  {invalidPosition !== undefined &&
                    ` Row ${invalidPosition} will be skipped.`}
                  {invalid > 1 && ' Invalid rows will be skipped.'}
                </p>
                <button
                  className={styles.primary}
                  onClick={onRun}
                  type="button"
                >
                  Confirm import
                </button>
              </>
            ) : null}
            {phase.kind === 'paused' && (
              <>
                <p className={styles.importCaption}>
                  Resume retries row {phase.position}.
                  {rows.some(row => row.status === 'unsent')
                    ? ' Remaining rows will follow in file order.'
                    : null}
                </p>
                <button
                  className={styles.primary}
                  onClick={onRun}
                  type="button"
                >
                  Resume import
                </button>
              </>
            )}
            {(preview && valid === 0) ||
            (phase.kind === 'complete' && invalid > 0) ? (
              <p className={styles.importCaption}>
                {rows.length === 0 && 'The file has no rows to import.'}
                {invalidPosition !== undefined &&
                  `Correct row ${invalidPosition} in your file and preview it again.`}
                {invalid > 1 &&
                  'Correct the invalid rows in your file and preview it again.'}
              </p>
            ) : null}
          </>
        )}
      </section>
      {phase.kind === 'complete' && (
        <output className={styles.importFlash}>
          <span aria-hidden="true" className={styles.flashIcon}>
            ✓
          </span>
          <span>
            <strong>
              {entity === 'market'
                ? 'Market import complete'
                : 'Brand import complete'}
            </strong>
            <small>{summary}</small>
          </span>
        </output>
      )}
    </>
  );
}
