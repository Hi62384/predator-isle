"""Build compact review images from actual CI screenshots, including failures."""
import base64
from pathlib import Path
import sys
from PIL import Image, ImageDraw

root = Path(sys.argv[1])
if not root.is_dir():
    print("No rendered screenshots available.")
    sys.exit(0)
groups = {
    "day": ["ClearBlue", "Sunny", "PartlyCloudy", "Cloudy", "Overcast", "ReferenceDaylight"],
    "flight": ["FlightHorizon-Sunny", "FlightHorizon-PartlyCloudy", "FlightHorizon-Cloudy",
               "Altitude-32-Cloud", "Altitude-1700-Cloud", "Altitude-5200-Cloud"],
    "lighting": ["Sun", "Dawn", "Dusk", "Midnight", "Moon", "SkyQuality-3"],
    "reported-views": ["GroundZenith-Cloudy", "GroundZenith-Clear", "MoonSurface", "MoonQuarter"],
    "cloud-edges": ["ReportedCloudEdges-0", "ReportedCloudEdges-90", "ReportedCloudEdges-180", "ReportedCloudEdges-270"],
    "upward-cloud-edges": ["ReportedUpwardCloudEdges-0", "ReportedUpwardCloudEdges-90",
                           "ReportedUpwardCloudEdges-180", "ReportedUpwardCloudEdges-270"],
    "night-gradients": ["ReportedNightClouds", "ReportedNightCloudsDirect", "RisingMoonSilver"],
    "horizon": ["FlightHorizonAway", "FlightHorizonQuality-0", "FlightHorizonQuality-2", "FlightHorizonQuality-3",
                "GroundReferenceShafts", "GroundReferenceNoShafts"],
}
for label, names in groups.items():
    available = [(name, root / (name + ".png")) for name in names if (root / (name + ".png")).is_file()]
    if not available:
        continue
    width, height = 320, 180
    sheet = Image.new("RGB", (width*2, (height+22)*((len(available)+1)//2)), (12, 18, 23))
    draw = ImageDraw.Draw(sheet)
    for i, (name, path) in enumerate(available):
        x, y = i%2*width, i//2*(height+22)
        with Image.open(path) as source:
            thumb = source.convert("RGB")
            thumb.thumbnail((width, height), Image.Resampling.LANCZOS)
            sheet.paste(thumb, (x+(width-thumb.width)//2,y+22+(height-thumb.height)//2))
        draw.text((x+8,y+5),name,fill=(232,235,238))
    file = root / ("Contact-" + label + ".jpg")
    sheet.save(file,quality=82,optimize=True)
    encoded = base64.b64encode(file.read_bytes()).decode("ascii")
    for i in range(0,len(encoded),3000):
        print("SKY_PREVIEW_"+label+"_"+str(i//3000)+":"+encoded[i:i+3000])
