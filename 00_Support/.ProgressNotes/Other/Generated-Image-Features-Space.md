# Generated image: features space

When she asks if the features fit, Yes means the README Features list renders in the generator's features box at full 28px with no shrink and nothing cut. Check this by running or replicating the measure in SCRIPT-GenerateModImages.py (write only to a copy, never into 00_Images/02_ImagesFinal). Partial means the font or spacing had to shrink. No means text was cut or the overflow notice was added. On the progress note, show only: Generated image fit: Yes (or Partial, or No).


The banner is 1920 by 1080 px. The features card sits at x 20, y 261, and is 445 px wide by 619 px tall. After 14 px of side padding and 24 px of top and bottom padding, the text area is 417 by 571 px.

The feature text comes only from the FEATURES or FEATURES SUMMARY section of the mod's README.txt in ActiveBuild. Wrapped README bullets are joined into one feature first. Other details and ModInfo are not used.

The font is DejaVu Sans, starting at 28 px, with line spacing 1.4. If the list is too tall, the script first shrinks the font, one size at a time, down to 14 px. If it is still too tall, it tightens line spacing down to 0.75. If it still does not fit, leftover features are dropped and the last lines become: and more! Full list in README.

Wrap is by measured pixel width, at word breaks. There is no character cap. First lines have no bullet. Continuation lines are indented 4 spaces. A smaller gap (0.65 of normal spacing) sits between features. Text is left-aligned and vertically centered in the box. A line that still does not fit after shrink is cut, not shown past the box.

At full 28 px, a line is 26 px tall and each next regular line adds 36 px. The 571 px box holds 16 regular lines. The 31-line cap is only a shrink and overflow limit, not how many lines fit at full size. The gaps between features are shorter (24 px at full size).

To check fit, run the real generator or its fit function on a copy, and look at the rendered image. Never write into 00_Images/02_ImagesFinal. Report the font size used, whether it shrank or was cut, how many wrapped text lines and gaps were used, and how many of the 571 px were used. Do not report line counts against the 31-line cap as if that were the room at full size.

Status colors: Yes (green #3FA266) if it fits at 28 px with nothing cut. Partial (yellow #E6B84A) if the font or spacing had to shrink. No (red #E06A6A) if text was cut or the overflow notice was added.
