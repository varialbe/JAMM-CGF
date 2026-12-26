/// fit_text(x, y, text, max_width)
/// Draws text at the current font and alignment, scaling down uniformly only if it exceeds max_width.
var text = string(argument2);
var max_width = argument3;
var width = string_width(text);
var scale = 1;
if (max_width > 0 && width > max_width) scale = max_width / width;
draw_text_transformed(argument0, argument1, text, scale, scale, 0);
