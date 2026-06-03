# File Matching And Normalization

The scanner must not trust filenames alone. It should classify files first, then link them using evidence.

## File Classification

```text
*.pdf          -> Patent PDF candidate
*.analysis.md -> Analysis Markdown candidate
*.data.ts     -> TypeScript data candidate
other         -> ignored or unknown
```

## Matching Evidence Priority

1. Explicit persisted user assignment.
2. Exact normalized lens key match between `.analysis.md` and `.data.ts`.
3. Patent numbers found inside Markdown or TypeScript linking to PDF filenames or PDF metadata.
4. High-confidence filename similarity.
5. Low-confidence candidates marked for review.

Current Phase 2 implementation covers:

- Exact normalized lens key grouping between `.analysis.md` and `.data.ts`.
- Patent references from Markdown/TypeScript text linked to PDF filenames.
- Unassigned patent PDF reporting when no analysis/data file references the PDF.

Persisted user assignments, PDF metadata parsing, filename similarity matching, and low-confidence candidate ranking remain later work.

## Lens Key Normalization

These names should group together:

```text
PanasonicG14mmf25II.analysis.md
PanasonicG14mmf25II.data.ts
Panasonic_G_14mm_f-2.5_II.data.ts
panasonic-g-14mm-f2.5-ii.analysis.md
```

Normalized key:

```text
panasonicg14mmf25ii
```

Rules:

- Lowercase.
- Remove `.analysis.md` and `.data.ts`.
- Remove spaces, hyphens, underscores, and punctuation.
- Normalize `f/2.5`, `f2.5`, `f-2-5`, and `f25` to `f25`.
- Normalize `14 mm`, `14-mm`, and `14mm` to `14mm`.
- Normalize `II`, `ii`, `mk ii`, and `mark ii` to `ii`.

## Patent Reference Extraction

Support references like:

```text
US20130148006A1
US7408719
JP2017167327A
WO2021117563A1
EP1234567A2
```

Extraction sources for the first implementation:

- PDF filenames.
- Markdown contents.
- TypeScript text using conservative scanning.

Patent references should be normalized to uppercase and stripped of separators where appropriate.

## PDF Assignment

A PDF named `US20130148006A1.pdf` should not automatically become a complete lens record.

Treat it as an unassigned patent file until:

- An analysis file references the same patent.
- A data file references the same patent.
- The user explicitly assigns it later.

Full PDF text parsing is outside MVP scope.
