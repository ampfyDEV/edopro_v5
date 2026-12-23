namespace Edosharp.Core.Enums
{
    public enum HintType : byte
    {
        Event = 1,
        Message = 2,
        SelectMsg = 3,
        OpSelected = 4,
        Effect = 5,
        Race = 6,
        Attrib = 7,
        Code = 8,
        Number = 9,
        Card = 10,
        Zone = 11,

        // EDOPro skill extensions (edopro/gframe/core_utils.h)
        Skill = 200,
        SkillCover = 201,
        SkillFlip = 202,
        SkillRemove = 203
    }
}
