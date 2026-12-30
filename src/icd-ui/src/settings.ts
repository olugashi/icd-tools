// The first name of the program, so that an update keeps the choices.
const keyOf = (name: string) => `icd-tools.${name}`;

/** Reads a choice of this browser. Returns null if there is none, or if the browser refuses access to its storage. */
export function readSetting<T>(name: string, isValid: (value: unknown) => boolean): T | null {
  try {
    const value: unknown = JSON.parse(localStorage.getItem(keyOf(name)) ?? 'null');
    return isValid(value) ? (value as T) : null;
  } catch {
    return null;
  }
}

/** Without access to the storage, the choice lasts until the page closes. */
export function saveSetting(name: string, value: unknown) {
  try {
    localStorage.setItem(keyOf(name), JSON.stringify(value));
  } catch {
    // Nothing to do.
  }
}
