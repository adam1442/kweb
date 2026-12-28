using Kweb.Layout.Boxes;

namespace Kweb.Layout.Block;

internal sealed partial class BlockLayout
{
    private LayoutResult FlexContents(LayoutBox box, ConstraintSpace space, LayoutUnit width, BoxStrut padding, LayoutUnit barWidth, LayoutUnit barHeight, BoxStrut edges, LayoutUnit? definite) =>
        new Kweb.Layout.Flex.FlexAlgorithm(this, box, space, width, padding, barWidth, barHeight, edges, definite).Run();
}
