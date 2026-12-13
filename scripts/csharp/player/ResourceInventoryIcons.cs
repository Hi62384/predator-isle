using Godot;

namespace PredatorIsle.Player;

internal static class ResourceInventoryIcons
{
    internal static Texture2D? Create(ResourceKind kind)
    {
        if (DisplayServer.GetName() == "headless") return null;
        // Purpose-drawn icons have the same silhouettes and palette as ground meshes.
        string art = kind switch
        {
            ResourceKind.Wood => "<g stroke='#483321' stroke-width='2' stroke-linejoin='round'><path fill='#92623c' d='M11 45L49 18l31 9-1 15-39 27z'/><path fill='#b88650' d='M10 45l30 10 39-28-30-9z'/><path fill='#d5ac76' d='M10 45l30 10v14L10 59z'/><path fill='#835331' d='M24 65l37-26 23 6v16L48 85z'/><path fill='#b17d47' d='M24 65l24 8 36-28-23-6z'/><path fill='#dfb67c' d='M24 65l24 8v12l-24-7z'/><path fill='none' stroke='#704a2b' d='M15 49l18 6m-16-1 14 5m19 1 25-17m-17 16 16-12M30 70l13 4m-11 0 11 4'/></g>",
            ResourceKind.Stone => "<g stroke='#39444a' stroke-width='2' stroke-linejoin='round'><path fill='#77878c' d='M9 63L19 37l25-14 24 12 12 25-13 18-36 4z'/><path fill='#aeb9b7' d='M19 37l25-14 24 12-16 19-24 3z'/><path fill='#8b999c' d='M19 37l9 20 3 25L9 63z'/><path fill='#59696f' d='M52 54l16-19 12 25-13 18-36 4z'/><path fill='#9ba5a5' d='M51 76l12-17 16-3 13 10-5 17-24 5z'/><path fill='#627279' d='M63 75l16-19 13 10-5 17-24 5z'/><path fill='none' stroke='#ccd1c9' opacity='.6' d='M24 38l17-9 17 7m-36 23 6 12'/></g>",
            ResourceKind.IronOre => "<g stroke='#373738' stroke-width='2' stroke-linejoin='round'><path fill='#575c5b' d='M8 67l9-31 26-18 29 14 17 29-13 21-42 5z'/><path fill='#858780' d='M17 36l26-18 29 14-17 19-21-1z'/><path fill='#444c4c' d='M34 50l21 1 17-19 17 29-13 21-42 5z'/><path fill='#a85d43' d='M20 40l12-8 15 7-2 14-17 6-12-8z'/><path fill='#d59974' d='M20 40l12-8 15 7-12 9z'/><path fill='#bf7953' d='M53 57l12-13 14 7 1 16-14 10-16-8z'/><path fill='#e5b08a' d='M53 57l12-13 14 7-13 11z'/><path fill='#98503b' d='M31 71l12-9 10 9-4 11-15 5z'/></g>",
            ResourceKind.Iron => "<g stroke='#37474c' stroke-width='2' stroke-linejoin='round'><path fill='#778e96' d='M8 58l10-14 48-9 18 14-4 16-54 13-18-9z'/><path fill='#c5d3d3' d='M18 44l48-9 18 14-54 12z'/><path fill='#526870' d='M30 61l54-12-4 16-54 13z'/><path fill='#82989e' d='M16 42l10-13 43-8 16 12-4 15-48 12-17-9z'/><path fill='#e0e6e3' d='M26 29l43-8 16 12-48 12z'/><path fill='#60747a' d='M37 45l48-12-4 15-48 12z'/><path stroke='#f2f5e9' fill='none' d='M29 31l38-7M22 46l11 8'/></g>",
            ResourceKind.Fiber => "<g fill='none' stroke-linecap='round'><path stroke='#536641' stroke-width='13' d='M13 69Q38 42 83 23M13 53Q45 52 82 45M13 76Q40 56 85 62M16 35Q40 52 82 79'/><path stroke='#b3c483' stroke-width='5' d='M13 67Q38 40 83 23M13 53Q45 52 82 45M13 76Q40 56 85 62M16 35Q40 52 82 79'/><path stroke='#e1d293' stroke-width='3' d='M15 58Q42 43 75 18M12 42Q45 64 80 69M23 79Q46 54 85 54M23 31Q50 53 86 36'/><path stroke='#8b6c40' stroke-width='11' d='M44 38l9 26'/><path stroke='#d3b680' stroke-width='3' d='M41 40l9 25m-4-27 9 24'/></g>",
            ResourceKind.Rope => "<g fill='none' stroke-linecap='round' stroke-linejoin='round'><path stroke='#574631' stroke-width='14' d='M52 17C10 15 4 70 41 79 86 93 100 36 60 27 26 17 19 63 49 65 76 67 79 36 56 38 38 38 35 55 53 54l16 27 15 7'/><path stroke='#bd9c66' stroke-width='10' d='M52 17C10 15 4 70 41 79 86 93 100 36 60 27 26 17 19 63 49 65 76 67 79 36 56 38 38 38 35 55 53 54l16 27 15 7'/><path stroke='#e9d3a4' stroke-width='3' stroke-dasharray='3 6' d='M52 17C10 15 4 70 41 79 86 93 100 36 60 27 26 17 19 63 49 65 76 67 79 36 56 38 38 38 35 55 53 54l16 27 15 7'/></g>",
            ResourceKind.Leather => "<g stroke='#5a3529' stroke-width='2' stroke-linejoin='round'><path fill='#784a36' d='M15 27l18-9 17 9 24-7 8 18-9 15 12 21-22 11-14-7-21 9-13-17 8-18z'/><path fill='#bd8058' d='M15 27l18-9 17 9 24-7 8 18-14 13 10 21-17 8-14-9-18 9-8-12 9-17z'/><path fill='#9c603f' d='M33 18l17 9 24-7 8 18-14 13-24-8z'/><path fill='#d6a077' d='M30 51l14-8 24 8-10 11-11 9-18 9-8-12z'/><path fill='none' stroke='#e1b48a' stroke-dasharray='3 4' d='M19 29l15-7 15 9 23-7 6 13-13 14 9 19-13 6-14-9-17 9-5-8 9-17z'/></g>",
            _ => ""
        };
        using var image = new Image();
        if (image.LoadSvgFromString("<svg xmlns='http://www.w3.org/2000/svg' width='96' height='96' viewBox='0 0 96 96'>" + art + "</svg>") != Error.Ok) return null;
        return ImageTexture.CreateFromImage(image);
    }
}
