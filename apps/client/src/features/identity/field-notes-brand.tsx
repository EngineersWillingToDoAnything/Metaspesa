import styles from './field-notes.module.css';

export default function FieldNotesBrand() {
  return (
    <span className={styles.brand}>
      <span className={styles.brandStamp} aria-hidden="true">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor">
          <path d="M4 8h16l1 13H3L4 8ZM8 10V6a4 4 0 0 1 8 0v4" />
        </svg>
      </span>
      <span>Metaspesa</span>
    </span>
  );
}
