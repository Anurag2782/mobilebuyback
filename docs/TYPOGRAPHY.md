# Typography

The frontend uses three locally bundled variable font families, with system sans-serif fallbacks. The shared font tokens are defined in [styles.scss](../frontend/src/styles.scss).

| Font | Token | Purpose and usage |
| --- | --- | --- |
| DM Sans Variable | `--font` | Default interface font: body copy, descriptions, navigation, labels, buttons, and form controls. |
| Bricolage Grotesque Variable | `--font-display` | Display font for page headings, brand wordmarks, and decorative headings or counters. |
| Inter Variable | `--font-data` | Data font for prices, estimates, totals, dashboard metrics, reference codes, and dense admin tables. Tabular numerals keep changing values aligned. |

Font packages are imported from `@fontsource-variable` in the shared stylesheet. UI controls generally inherit the default interface font; reserve the display and data fonts for their named roles to keep typography consistent.
