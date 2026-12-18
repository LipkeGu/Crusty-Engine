#type vertex
#version ##GL_VERSION##0 core

layout(location = 0) in vec2 Position;
layout(location = 1) in vec2 TexCoord;

out vec2 passTexcoord;

void main()
{
	passTexcoord = TexCoord;
	gl_Position = vec4(Position, 0.0f, 1.0f);
}

#type fragment
#version ##GL_VERSION##0 core

in vec2 passTexcoord;
out vec4 outColor;

uniform sampler2D texMinimap;
uniform vec2 uCenter;
uniform float uZoom;

void main()
{
	// Ausschnitt um die Kamera (uZoom = sichtbarer Anteil der Weltkarte)
	vec2 uv = uCenter + (passTexcoord - 0.5) * uZoom;

	if (uv.x < 0.0 || uv.y < 0.0 || uv.x > 1.0 || uv.y > 1.0)
	{
		outColor = vec4(0.05f, 0.07f, 0.10f, 1.0f);
		return;
	}

	outColor = texture(texMinimap, uv);
}
