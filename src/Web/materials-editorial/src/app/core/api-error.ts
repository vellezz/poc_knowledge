export interface ProblemItem {
  code?: string;
  message?: string;
  line?: number | null;
  field?: string | null;
}

const MESSAGES: Record<string, string> = {
  retry_later: 'Vimeo chwilowo nie przyjmuje filmów. Spróbuj ponownie za chwilę.',
  video_not_supported: 'To wdrożenie nie obsługuje wideo: Vimeo nie jest skonfigurowane.',
};

/** A refusal of the API, ready to be shown. */
export class ApiError extends Error {
  constructor(
    readonly status: number,
    readonly code: string | null,
    message: string,
    readonly items: readonly ProblemItem[] = [],
  ) {
    super(message);
  }

  static from(status: number, body: unknown): ApiError {
    const problem = (typeof body === 'object' && body ? body : {}) as Record<string, unknown>;
    const text = (value: unknown) => (typeof value === 'string' && value ? value : null);
    const code = text(problem['code']);
    const items = Array.isArray(problem['errors']) ? (problem['errors'] as ProblemItem[]) : [];
    if (status === 0) return new ApiError(0, null, 'Brak połączenia z serwerem.');
    const message = (code && MESSAGES[code]) || text(problem['detail']) || messageOf(status) || text(problem['title']) || `Błąd ${status}.`;
    return new ApiError(status, code, message, items);
  }
}

function messageOf(status: number): string | null {
  switch (status) {
    case 401:
      return 'Aplikacja główna przekazała token, którego serwis nie przyjmuje.';
    case 403:
      return 'Nie masz uprawnień do tej operacji.';
    case 404:
      return 'Nie znaleziono.';
    case 413:
      return 'Plik jest za duży.';
    case 503:
    case 504:
      return 'Serwis chwilowo nie odpowiada. Spróbuj ponownie.';
    default:
      return null;
  }
}

export function messageFrom(error: unknown): string {
  if (error instanceof TypeError) return 'Brak połączenia z serwerem.';
  if (error instanceof Error) return error.message;
  return 'Nieznany błąd.';
}
