from barcode import Code128
from barcode.writer import ImageWriter

code = "100000000004"

barcode = Code128(code, writer=ImageWriter())
barcode.save(f"barcode_{code}")

print(f"Создан файл barcode_{code}.png")