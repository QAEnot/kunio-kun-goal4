using Kunio.Game.Content.TeamFiles;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;

namespace Kunio.Game.Content.Tests.Teams;

public sealed class TeamArtLayerTests
{
    [Fact]
    public void EmptyDrawingsKeepTheLegacyFormatAndRestoringItClearsAllCustomLayers()
    {
        var art = new TeamArt();
        byte[] legacy = art.ToBytes();
        Assert.Equal(TeamArt.FileSize, legacy.Length);
        Assert.Equal("KTEAMAR1", System.Text.Encoding.ASCII.GetString(legacy, 0, 8));
        var drawing = art.EditDrawing(2, 255, true);
        Assert.Equal(legacy, art.ToBytes());
        drawing.Base = new byte[PixelLayers.FrameSize];
        drawing.Base[12] = 15;
        drawing.Layers.Add(new PixelLayer("Номер", new byte[PixelLayers.FrameSize]) { Visible = false });
        drawing.Layers[0].Pixels[12] = 2;
        art.BadgeLayers.Layers.Add(new PixelLayer("Stripe", new byte[art.Emblem.Length]));
        art.BadgeLayers.Layers[0].Pixels[5] = 3;
        byte[] saved = art.ToBytes();
        Assert.Equal((byte)'2', saved[7]);
        var clone = art.Clone();
        var copy = clone.Drawing(2, 255, true)!;
        Assert.Equal("Номер", copy.Layers[0].Name);
        Assert.Null(clone.Drawing(2, 255, false));
        Assert.Null(clone.Drawing(2, 254, true));
        Assert.Null(clone.Drawing(1, 255, true));
        Assert.Equal(15, copy.Flatten()[12]);
        Assert.Equal(3, clone.BadgeLayers.Layers[0].Pixels[5]);
        Assert.Equal(saved, clone.ToBytes());
        copy.Layers[0].Visible = true;
        Assert.Equal(2, copy.Flatten()[12]);
        Assert.Equal(15, drawing.Flatten()[12]);
        clone.Restore(legacy);
        Assert.True(clone.BadgeLayers.Empty);
        Assert.Null(clone.Drawing(2, 255, true));
        Assert.Equal(legacy, clone.ToBytes());
    }

    [Fact]
    public void RejectsMalformedDimensionsSlotsAndLayerRecords()
    {
        var art = new TeamArt();
        var drawing = art.EditDrawing(0, 0, false);
        drawing.Base = new byte[12];
        Assert.Throws<FormatException>(() => art.ToBytes());
        drawing.Base = new byte[PixelLayers.FrameSize];
        drawing.Base[4] = 16;
        Assert.Throws<FormatException>(() => art.ToBytes());
        drawing.Base[4] = 1;
        var file = art.ToBytes();
        Assert.Throws<FormatException>(() => TeamArt.Parse(file[..^1]));
        Assert.Throws<FormatException>(() => TeamArt.Parse([..file, 0]));
        var bad = file.ToArray();
        bad[TeamArt.FileSize + 4] = 127;
        Assert.Throws<FormatException>(() => TeamArt.Parse(bad));
        bad = file.ToArray();
        bad[TeamArt.FileSize + 3] = 255;
        Assert.Throws<FormatException>(() => TeamArt.Parse(bad));
        bad = file.ToArray();
        bad[TeamArt.FileSize] = 2;
        Assert.Throws<FormatException>(() => TeamArt.Parse(bad));
        for (int i = 0; i <= PixelLayers.Limit; i++) drawing.Layers.Add(new PixelLayer("X", drawing.Base));
        Assert.Throws<FormatException>(() => art.ToBytes());
    }

    [Fact]
    public void FrameLayersSurviveDuplicationAndMustMatchTheVisiblePixels()
    {
        var drawing = new PixelLayers { Base = new byte[PixelLayers.FrameSize] };
        drawing.Base[123] = 4;
        drawing.Layers.Add(new PixelLayer("Outline", new byte[PixelLayers.FrameSize]));
        drawing.Layers[0].Pixels[123] = 8;
        var phase = new PhaseDraft { Pixels = drawing.Flatten(), Layers = drawing.EncodeFrame() };
        var copy = phase.Copy();
        phase.Pixels[123] = 3;
        Assert.Throws<ArgumentException>(() => phase.Compile());
        phase.Layers[0] = 0;
        Assert.Throws<FormatException>(() => phase.Compile());
        SkillPhase compiled = copy.Compile();
        Assert.Equal(8, compiled.Pixels[123]);
        Assert.Equal(4, PixelLayers.DecodeFrame(compiled.Layers).Base![123]);
        Assert.Equal(copy.Layers, compiled.Layers.ToArray());
        copy.Layers![0] = 0;
        Assert.NotEqual(copy.Layers, compiled.Layers.ToArray());
    }
}
