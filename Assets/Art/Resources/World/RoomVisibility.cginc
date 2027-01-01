#ifndef SANCTUARY_ROOM_VISIBILITY
#define SANCTUARY_ROOM_VISIBILITY
float4 _RoomFrame;  // center and local right in XZ
float4 _RoomBounds; // half extents and entry fade

float roomOcclusion(float3 world, float ownOpen)
{
    if (_RoomBounds.z<=0 || ownOpen>0 || world.y<=.16) return 0;
    // Trace the orthographic view ray through the fragment to the occupied
    // room. Include the height of actors and markers, not just the floor.
    float3 eye=UNITY_MATRIX_V[2].xyz;
    float2 slope=eye.xz/max(.01,eye.y);
    float2 right=_RoomFrame.zw;
    float2 back=float2(-right.y,right.x);
    // A low wall cannot obscure anything above it along this ray.
    float halfHeight=min(world.y,2.6)*.5;
    float2 offset=world.xz-_RoomFrame.xy-slope*(world.y-halfHeight);
    float2 local=float2(dot(offset,right),dot(offset,back));
    float2 padding=abs(float2(dot(slope,right),dot(slope,back)))*halfHeight;
    float2 edge=abs(local)-_RoomBounds.xy-padding;
    return _RoomBounds.z*(1-smoothstep(.35,1.05,max(edge.x,edge.y)));
}
#endif
