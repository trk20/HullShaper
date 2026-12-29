using System;
using System.Collections.Generic;
using UnityEngine;

namespace HullShaper.Mod;

/// <summary>Structural material that comes as a 1 m block and as 2, 3 and 4 m beams, with the game's item ids for each length.</summary>
internal sealed class BeamMaterial
{
    private readonly Guid[] _items;

    private BeamMaterial(string name, Color colour, string block, string beam2, string beam3, string beam4)
    {
        Name = name;
        Colour = colour;
        _items = [new Guid(block), new Guid(beam2), new Guid(beam3), new Guid(beam4)];
    }

    public string Name { get; }

    public Color Colour { get; }

    public Guid ItemFor(int length) => _items[length - 1];

    public static IReadOnlyList<BeamMaterial> All { get; } =
    [
        new("Wood", new Color(0.62f, 0.44f, 0.26f), "9a0ae372-beb4-4009-b14e-36ed0715af73", "de36c624-8c78-4b52-8d86-431cec16a306", "39553630-8281-40e4-96fb-b01c1f3537e6", "05475442-0e52-4e0b-9fbb-2715f0e54f97"),
        new("Metal", new Color(0.58f, 0.60f, 0.64f), "ab699540-efc8-4592-bc97-204f6a874b3a", "2a22f176-01c2-42f2-a7d2-2c7054504aa9", "46f54639-5f91-4731-93eb-e5c0a7460538", "a7f5d8de-4882-4111-9d01-436493e5b2d8"),
        new("Alloy", new Color(0.70f, 0.78f, 0.86f), "3cc75979-18ac-46c4-9a5b-25b327d99410", "8f9dbf41-6c2d-4e7b-855d-b2432c6942a2", "649f2aec-6f59-4157-ac01-0122ce2e6dad", "9411e401-27da-4546-b805-3334f200f055"),
        new("Heavy armour", new Color(0.34f, 0.36f, 0.40f), "0c03433e-8947-4e7d-9dec-793526fe06d1", "242e07fa-399f-4caa-bfc2-1b77bd2bd538", "49714981-369a-4158-aff6-e562ee5f98d5", "867cea4e-6ea4-4fe2-a4a1-b6230308f8f1"),
        new("Stone", new Color(0.72f, 0.70f, 0.66f), "710ee212-563b-42f8-acd1-57515479524d", "6cd6c6bd-da8b-483f-ace2-fa427a07d91a", "d47815a1-9052-4885-8d17-8c9cb3eab72b", "c7a19161-b361-4074-8c51-2398a0a70d1b"),
        new("Lead", new Color(0.40f, 0.44f, 0.52f), "e71e6f97-fbe8-4bf5-9645-d15179ba0c17", "d5e50322-fbc0-4e09-bfab-050f431146a9", "19ee2ba3-9443-4a44-97fd-bad9b1443895", "f5d2db25-114e-473a-8313-96831ccd011e"),
        new("Rubber", new Color(0.20f, 0.20f, 0.22f), "6c0bab88-aa88-4825-9cf5-55df36aa12b8", "7e0913f6-9961-4697-b9cb-c87ca8b90dd7", "1fb9209d-f982-4326-847d-f276aef5dce2", "39cf32c0-8fde-4f01-9b68-977624fffe69"),
        new("Glass", new Color(0.70f, 0.90f, 0.95f), "2d519ca8-1f12-4a8e-9340-aa6648b5e799", "aa355fd9-295c-43f3-9f11-7a781a9808b0", "049b9d0c-1cb3-4511-be7f-9fad6e0a607e", "395179c1-37a0-4250-851b-5bc19fd601b6"),
    ];
}
