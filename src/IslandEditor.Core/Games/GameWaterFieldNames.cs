using System.Collections.Generic;

namespace IslandEditor.Core.Games;

// The water constants that appear in a shipped shader cbuffer but have no field in the shipped
// ambient XML documents.
//
// Every name below is PROVEN — read out of an extracted, shipped `.fxh` at the line given, so each is
// a `shipped shader file:line` citation as AGENTS.md requires:
//
//   cDayNight                 data/shaders/include/constants.fxh:84   (cbPerFrame, x day / y night / z day value / w night value)
//   cLgtCamBoundActive        data/shaders/include/constants.fxh:131
//   cLgtDirectionUncapped     data/shaders/include/constants.fxh:134
//   cWaterQuality             data/shaders/include/constants.fxh:205
//   cInlandWaterHeightOffset  data/shaders/include/constants_inland_water.fxh:19  (cbInlandWater)
//   cScatteringSunColor       data/shaders/include/constants_scattering.fxh:26    (cbScattering)
//
// The same names and their cbuffer destinations are tabulated at docs/anno1800/water/ANNO1800-WATER.md §5.2:467-472
// and docs/anno1800/ANNO1800-14-LIGHTING-ATMOSPHERE-POST.md:43.
//
// What is NOT proven: that the shipped *ambient XML* has no element for these five. That negative was
// not re-verified exhaustively — docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md §2.9 records it as UNKNOWN. (The
// `ENGINE-WATER.md §8.7` citation in docs/anno1800/ANNO1800-25-VIEWER-LITERALS-AUDIT.md:319 means §8 item 7 of that document,
// which is `cWaterQuality`'s source and does exist; the dotted form is just a section numbering
// convention.) The member name therefore says only what is known — these are shader-only names — and
// makes no claim about the XML.
public sealed record GameWaterFieldNames(IReadOnlyList<string> ShaderOnlyFields, string? ScatteringSunColourField);
