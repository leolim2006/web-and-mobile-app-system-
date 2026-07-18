Put eng.traineddata here for the OCR (Scan Student ID Card) feature to work.

Download it from the official Tesseract tessdata repo, e.g.:
    https://github.com/tesseract-ocr/tessdata/raw/main/eng.traineddata

This mirrors the python app's requirement to install the Tesseract OCR
engine separately (id_scanner.py's HAVE_TESSERACT check) - without this
file, the barcode-decode half of the scanner still works fine, but the
OCR text fields (Name / Student ID / Expiry Date) will come back blank
with a note explaining why, exactly like the desktop app does when
pytesseract/Tesseract isn't installed.
