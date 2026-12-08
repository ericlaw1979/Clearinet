(This documentation page is referenced directly by the "Add Columns..." dialog box)

The Exchanges List at the left side of the user interface provides a list of captured (or loaded) [Web Exchanges](EXCHANGES.md). By default, the columns of this list show the most useful attributes of the Exchange, including the URL, request method, response size and content-type and so on. However, depending on your needs, you may find it useful to add new columns.

To do so, you can:

- Add a new column by right-clicking the column headers and choosing `Add Columns...` and then choosing what data to show in your new column. Currently, you can add columns for Request Headers, Response Headers, Flags on the Exchange, Timers, or miscellaneous computed columns. When you set the title for your new column, a leading # (e.g. `# Links`) will cause the column to sort numerically rather than as a string.

- Bind a script function to a new column; click Rules > Customize Rules and look for the `BindUIColumn` attribute to find a sample of doing this.

## Finding similar images

Choose the computed field `ImageFingerprint` (`@calc.ImageFingerprint` in scripts) to compare image content rather than file bytes. This uses only .NET Framework imaging APIs, without extra libraries or external converters. Resizing or converting a JPEG to PNG should usually produce a similar fingerprint, not necessarily an identical one.

The fixed-width value is `CCCC-HHHHHHHHHHHHHHHH`:

- `CCCC` interleaves the bits of the thumbnail's average red, green, and blue (five bits per channel, a Morton/Z-order color key). Text sorting groups broad colors together rather than prioritizing red alone.
- `HHHHHHHHHHHHHHHH` is a 64-bit difference hash (dHash), describing horizontal brightness changes in a 9-by-8 thumbnail. To compare two candidates more reliably than sorting, count differing **bits** in these hash suffixes (XOR, then population count): fewer is more similar. Zero is not proof of identical images.

Sorting is a browsing aid, **not** a nearest-neighbor search: color quantization boundaries can separate similar images, and numeric/lexical hash distance is not perceptual distance. Different images can collide, especially flat colors or simple gradients; crops, rotations, or significant edits can change the fingerprint substantially. Keep `md5(ResponseBody)` for byte-for-byte comparisons.

The thumbnail is rendered on white, so transparent images compare with their white-background appearance. Animated/multipage images use the first frame. Supported formats are those decoded by GDI+ (including JPEG, PNG, GIF, BMP, and TIFF); this column does not invoke WebP/AVIF/JXL converters. Empty and unrecognized bodies yield no value; corrupt or unsupported recognized images and HTTP decoding errors are reported through the existing column-error log.

Only 72 thumbnail pixels are examined, but decoding/resampling the source still costs time and memory proportional to the image. Unlike `ImageDimensions`, this is not a header-only operation. Add the column when needed, especially for captures containing large images; values are recomputed on refresh to avoid stale results when response bytes are edited.
