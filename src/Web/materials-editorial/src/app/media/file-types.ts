const MEGABYTE = 1024 * 1024;

/** What the registry takes. The type goes by the extension: not every system knows the type of every file. */
const TYPES: Record<string, { kind: string; type: string }> = {
  jpg: { kind: 'image', type: 'image/jpeg' },
  jpeg: { kind: 'image', type: 'image/jpeg' },
  png: { kind: 'image', type: 'image/png' },
  webp: { kind: 'image', type: 'image/webp' },
  gif: { kind: 'image', type: 'image/gif' },
  svg: { kind: 'image', type: 'image/svg+xml' },
  mp3: { kind: 'audio', type: 'audio/mpeg' },
  m4a: { kind: 'audio', type: 'audio/mp4' },
  aac: { kind: 'audio', type: 'audio/aac' },
  ogg: { kind: 'audio', type: 'audio/ogg' },
  wav: { kind: 'audio', type: 'audio/wav' },
  mp4: { kind: 'video', type: 'video/mp4' },
  mov: { kind: 'video', type: 'video/quicktime' },
  webm: { kind: 'video', type: 'video/webm' },
  pdf: { kind: 'attachment', type: 'application/pdf' },
  docx: { kind: 'attachment', type: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document' },
  xlsx: { kind: 'attachment', type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' },
  pptx: { kind: 'attachment', type: 'application/vnd.openxmlformats-officedocument.presentationml.presentation' },
};

/** The largest file of a kind in megabytes; for a video the service decides. */
const LIMITS: Record<string, number> = { image: 20, audio: 300, attachment: 50 };

const known = ({ name }: File) => TYPES[name.slice(name.lastIndexOf('.') + 1).toLowerCase()];

export const kindOf = (file: File): string | undefined => known(file)?.kind;

/** The same file under the type the registry knows. */
export function typed(file: File): File {
  const type = known(file)?.type ?? file.type;
  return type === file.type ? file : new File([file], file.name, { type });
}

/** Extensions for a file field: of one kind, or of all. */
export const extensionsOf = (kind?: string): string =>
  Object.entries(TYPES)
    .filter(([, type]) => !kind || type.kind === kind)
    .map(([extension]) => `.${extension}`)
    .join(',');

/** Why a file will not be taken, before it is sent. */
export function refusalOf(file: File): string | null {
  const kind = kindOf(file);
  if (!kind) return 'Tego rodzaju pliku nie można dodać.';
  const limit = LIMITS[kind];
  return limit && file.size > limit * MEGABYTE ? `Plik jest za duży. Największy może mieć ${limit} MB.` : null;
}
