#type vertex
#version ##GL_VERSION##0 core

layout(location = 0) in vec2 Position;

void main()
{
	gl_Position = vec4(Position, 0.0f, 1.0f);
}

#type fragment
#version ##GL_VERSION##0 core

out vec4 outColor;

void main()
{
	outColor = vec4(1.0f, 0.25f, 0.15f, 1.0f);
}
