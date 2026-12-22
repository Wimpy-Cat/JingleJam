using System;
using UnityEngine;

[Serializable]
public struct TutorialSlide
{
    [SerializeField] private string _title;
    [SerializeField] private Sprite _image;
    [TextArea(2, 4)]
    [SerializeField] private string _description;

    public string Title => _title;
    public Sprite Image => _image;
    public string Description => _description;
}

[CreateAssetMenu(fileName = "data_tutorial_config", menuName = "Data/UI/Tutorial Config")]
public class TutorialConfig : ScriptableObject
{
    [SerializeField] private TutorialSlide[] _slides = Array.Empty<TutorialSlide>();

    public TutorialSlide[] Slides => _slides;
}
