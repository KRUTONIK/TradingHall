from __future__ import annotations

from io import BytesIO

from fastapi import FastAPI, File, UploadFile
from fastapi.responses import JSONResponse
from PIL import Image
from pyzbar.pyzbar import decode
import uvicorn

app = FastAPI(title="Python Barcode Scanner")
DEVICE_NAME = "Python Barcode Scanner"


@app.get("/api/barcode/status")
def get_status():
    return {
        "success": True,
        "status": "Ready",
        "deviceName": DEVICE_NAME,
    }


@app.post("/api/barcode/recognize")
async def recognize_barcode(file: UploadFile = File(...)):
    content = await file.read()
    if not content:
        return JSONResponse(
            {
                "success": False,
                "barcode": None,
                "format": None,
                "message": "Файл изображения не выбран",
            }
        )

    try:
        image = Image.open(BytesIO(content))
    except Exception:
        return JSONResponse(
            {
                "success": False,
                "barcode": None,
                "format": None,
                "message": "Файл не похож на изображение",
            }
        )

    barcodes = decode(image)
    if not barcodes:
        return {
            "success": False,
            "barcode": None,
            "format": None,
            "message": "Штрихкод не найден на изображении",
        }

    first = barcodes[0]
    barcode = first.data.decode("utf-8")
    barcode_format = first.type
    message = "Штрихкод распознан"


    return {
        "success": True,
        "barcode": barcode,
        "format": barcode_format,
        "message": message,
    }



uvicorn.run(app, host="0.0.0.0", port=8091)