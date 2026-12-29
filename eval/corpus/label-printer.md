# Label printer service

`label-printer` turns a booking into a PDF label that depots can scan.

## Formats

Labels are printed in A6 by default. The older 4x6 inch format is available with the `format=us` parameter.

## Barcodes

The barcode is Code 128 and contains the 14-digit parcel number. The last digit is a checksum.

## Performance

Fonts are loaded once at startup, which takes around 15 seconds. The readiness probe stays red until that is finished.

## Known limits

A recipient name longer than 40 characters is cut on the label. The full name is still stored with the booking.
