#ifndef NP_PLANT_TOUCH_INCLUDED
#define NP_PLANT_TOUCH_INCLUDED
// Plants bend away from the player's legs and swing back (values from PlantTouch.cs). Used by every plant shader.
// _NP_Touch: xyz = where the legs are or were, w = reach in metres (0 = unused).
// _NP_TouchPush: xz = push along the walk, y = push outwards, w = rustle of the leaves.
// _NP_TouchAge: x = seconds since the legs left this place, below 0 = they are there now. The swing back is worked out per
// blade from it, so neighbours never swing in step.
#define NP_TOUCHES 7
float4 _NP_Touch[NP_TOUCHES];
float4 _NP_TouchPush[NP_TOUCHES];
float4 _NP_TouchAge[NP_TOUCHES];

float3 NP_PlantTouchWS(float3 positionWS, float rootY)
{
    float2 bend = 0;
    float lift = 0, rustle = 0;
    // Every plant has its own pace: a smooth pattern over the ground, so one plant never tears apart.
    float pattern = sin(dot(positionWS.xz, float2(2.3, 1.7))) + sin(dot(positionWS.xz, float2(-1.9, 3.1)) + 1.3);
    float pace = 8.6 + pattern * 1.1;
    for (int i = 0; i < NP_TOUCHES; i++)
    {
        float reach = _NP_Touch[i].w;
        float2 away = positionWS.xz - _NP_Touch[i].xz;
        float distance = length(away);
        float height = positionWS.y - _NP_Touch[i].y;
        // Only what the body can reach: nothing at the root, crowns of trees stay still.
        float fall = saturate(1 - distance / max(reach, .001)) * step(.001, reach);
        fall *= step(rootY - _NP_Touch[i].y, .55); // things carried in the hand do not bend
        fall = fall * fall * (3 - 2 * fall) * pow(saturate(height * 1.7), 1.5) * saturate((2.1 - height) * 1.6);
        float age = _NP_TouchAge[i].x;
        if (age >= 0)
        {
            // Swings back past upright and settles, the tips a little behind the stem; eased in so nothing jumps.
            float late = max(0, age - saturate(height) * .07);
            fall *= smoothstep(0, .16, age) * exp(-2.9 * late) * cos(pace * late);
        }
        // Outwards only beside the body and never right under it: pushed from its middle a bush would open like a bowl.
        float2 aside = away * min(1 / max(distance, .001), 1.8);
        bend += (aside * _NP_TouchPush[i].y + _NP_TouchPush[i].xz) * fall;
        rustle = max(rustle, _NP_TouchPush[i].w * abs(fall));
        lift = max(lift, height * step(.0001, abs(fall)));
    }
    float amount = length(bend);
    float most = max(.02, lift * .38);
    if (amount > most) { bend *= most / amount; amount = most; }
    // Leaves tremble, neighbours not in step.
    float beat = _Time.y * 17 + dot(positionWS, float3(5.3, 3.1, 4.7));
    bend += float2(sin(beat), cos(beat * .83 + 1.7)) * rustle;
    // A bent stem is not longer: the tip comes down.
    return float3(bend.x, -amount * amount / max(.15, lift * 2), bend.y);
}

/// Offset in object space; mask = 0 for stiff parts such as trunks.
float3 NP_PlantTouchOS(float3 positionOS, float mask)
{
    float3 offset = NP_PlantTouchWS(TransformObjectToWorld(positionOS), -100000) * mask;
    return mul((float3x3)GetWorldToObjectMatrix(), offset);
}
/// For crops and other plants that can also be carried: does nothing while held above the ground.
float3 NP_CropTouchOS(float3 positionOS)
{
    float3 offset = NP_PlantTouchWS(TransformObjectToWorld(positionOS), GetObjectToWorldMatrix()._m13);
    return mul((float3x3)GetWorldToObjectMatrix(), offset);
}
#endif
