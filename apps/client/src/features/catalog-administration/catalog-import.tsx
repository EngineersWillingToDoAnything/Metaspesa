'use client';

import { useRef, useState, type SubmitEvent } from 'react';

import {
  registerBrand,
  registerMarket,
} from '@/infrastructure/rest-catalog-administration';

import {
  previewRow,
  resolveImportRow,
  type ImportEntity,
  type ImportRow,
} from './catalog-import-rows';
import { ImportReport, type ImportPhase } from './import-report';

import styles from './catalog-administration.module.css';

type SelectedImport =
  { filename: string; error: string } | { filename: string; rows: ImportRow[] };

const examples = {
  brand: [{ name: 'Kaiku' }, { name: 'Pascual' }],
  market: [
    { logoUrl: 'https://example.org/market.svg', name: 'Alcampo' },
    { name: 'Mercadona' },
  ],
};

const importRowTimeoutMs = 30_000;

export function CatalogImport({
  entity,
  onAttemptFinished,
  onResults,
}: Readonly<{
  entity: ImportEntity;
  onAttemptFinished?: () => void;
  onResults?: (rows: ImportRow[]) => void;
}>) {
  const [selected, setSelected] = useState<SelectedImport>();
  const [phase, setPhase] = useState<ImportPhase>({ kind: 'preview' });
  const [reading, setReading] = useState(false);
  const actionPending = useRef(false);
  const example = `${entity}s.json`;

  async function preview(event: SubmitEvent<HTMLFormElement>) {
    event.preventDefault();
    const file = new FormData(event.currentTarget).get('file');
    if (!(file instanceof File) || !file.name || actionPending.current) return;

    actionPending.current = true;
    setReading(true);
    try {
      const contents = await file.text();
      let value: unknown;
      try {
        value = JSON.parse(contents);
      } catch {
        setSelected({ error: 'Malformed JSON', filename: file.name });
        return;
      }
      if (!Array.isArray(value)) {
        setSelected({ error: 'Expected a JSON array', filename: file.name });
        return;
      }
      setSelected({
        filename: file.name,
        rows: value.map((row: unknown, index) =>
          previewRow(entity, row, index),
        ),
      });
    } catch {
      setSelected({ error: 'Could not read the file', filename: file.name });
    } finally {
      setReading(false);
      actionPending.current = false;
    }
  }

  async function run() {
    if (!selected || !('rows' in selected) || actionPending.current) return;
    actionPending.current = true;
    const resuming = phase.kind === 'paused';
    const { filename } = selected;
    const rows = [...selected.rows];
    setPhase({ kind: 'running', resuming });

    function updateRow(index: number, row: ImportRow) {
      rows[index] = row;
      const updated = [...rows];
      setSelected({ filename, rows: updated });
      onResults?.(updated);
    }

    try {
      for (const [index, row] of rows.entries()) {
        if (
          row.status !== 'unsent' &&
          row.status !== 'unknown' &&
          row.status !== 'denied'
        ) {
          continue;
        }
        const { logoUrl, name } = row;
        const importOptions = {
          recoverSession: false,
          signal: AbortSignal.timeout(importRowTimeoutMs),
        };
        updateRow(index, { ...row, detail: undefined, status: 'sending' });
        const result = await (entity === 'market'
          ? registerMarket({ logoUrl, name }, importOptions)
          : registerBrand({ name }, importOptions));
        const outcome = resolveImportRow(entity, row, result);
        updateRow(index, outcome.row);
        if (outcome.pause) {
          setPhase({
            ...outcome.pause,
            kind: 'paused',
            position: row.position,
          });
          return;
        }
      }
      setPhase({ kind: 'complete' });
    } finally {
      actionPending.current = false;
      onAttemptFinished?.();
    }
  }

  function changeFile() {
    setSelected(undefined);
    setPhase({ kind: 'preview' });
  }

  if (selected) {
    return (
      <ImportReport
        entity={entity}
        filename={selected.filename}
        error={'error' in selected ? selected.error : undefined}
        rows={'rows' in selected ? selected.rows : []}
        phase={phase}
        onChangeFile={changeFile}
        onRun={run}
      />
    );
  }

  const contents = JSON.stringify(examples[entity], null, 2);
  return (
    <form className={styles.importSource} onSubmit={preview}>
      <p>
        Use a JSON array with a name for each {entity}.
        {entity === 'market' && ' A logo URL is optional.'}
      </p>
      <a
        className={styles.example}
        download={example}
        href={`data:application/json;charset=utf-8,${encodeURIComponent(contents)}`}
      >
        Download {example}
      </a>
      <label>
        <span>JSON file</span>
        <input
          accept=".json,application/json"
          disabled={reading}
          name="file"
          required
          type="file"
        />
      </label>
      <button className={styles.primary} disabled={reading} type="submit">
        {reading ? 'Reading file…' : 'Preview import'}
      </button>
    </form>
  );
}
