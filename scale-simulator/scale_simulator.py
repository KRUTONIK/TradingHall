from datetime import datetime, timezone
from random import uniform

from flask import Flask, jsonify
from flask_cors import CORS


app = Flask(__name__)
CORS(app)

DEVICE_NAME = "Python Scale Simulator"


@app.get("/api/scale/status")
def get_status():
    return jsonify(
        {
            "success": True,
            "status": "Ready",
            "deviceName": DEVICE_NAME,
        }
    )


@app.get("/api/scale/weight")
def get_weight():
    weight = round(uniform(0.100, 10.000), 3)
    return jsonify(
        {
            "success": True,
            "weight": weight,
            "unit": "kg",
            "deviceName": DEVICE_NAME,
            "createdAt": datetime.now(timezone.utc).isoformat().replace("+00:00", "Z"),
        }
    )



app.run(host="0.0.0.0", port=8090)
