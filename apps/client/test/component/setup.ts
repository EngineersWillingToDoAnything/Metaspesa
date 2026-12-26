import '@testing-library/jest-dom/vitest';

if (
  typeof HTMLDialogElement !== 'undefined' &&
  typeof HTMLDialogElement.prototype.showModal !== 'function'
) {
  // JSDOM does not implement modal dialogs. Firefox verifies focus and dismissal.
  Object.defineProperties(HTMLDialogElement.prototype, {
    close: {
      value(this: HTMLDialogElement) {
        this.open = false;
        this.dispatchEvent(new Event('close'));
      },
    },
    showModal: {
      value(this: HTMLDialogElement) {
        this.open = true;
      },
    },
  });
}
