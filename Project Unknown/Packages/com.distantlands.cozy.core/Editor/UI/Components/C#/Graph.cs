using DistantLands.Cozy;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

[UxmlElement]
partial class Graph : VisualElement
{
    
    public Graph()
    {
        Init();
    }

    public void Init()
    {
        style.display = CozyWeather.Graphs ? DisplayStyle.Flex : DisplayStyle.None;
    }

}