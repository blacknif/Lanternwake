using DistantLands.Cozy;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

[UxmlElement]
partial class Tooltip : VisualElement
{
    const string DefaultMessage =
        "This is a helpful tooltip for the user that explains a particular part of the COZY Ecosystem in an easy to digest manner.";

    private string _message = DefaultMessage;

    private Label MessageBox => this.Q<Label>();

    // Replaces the old UxmlTraits + UxmlStringAttributeDescription.
    // UXML usage stays the same: <Tooltip message="..." />
    [UxmlAttribute("message")]
    public string message
    {
        get => _message;
        set
        {
            _message = value;
            if (MessageBox != null) MessageBox.text = value;
        }
    }

    public Tooltip()
    {
        Init();
    }

    public Tooltip(string message)
    {
        Init(message);
    }

    public void Init(string message)
    {
        _message = message;
        Init();
    }

    public void Init()
    {
        Clear();

        style.display = CozyWeather.Tooltips ? DisplayStyle.Flex : DisplayStyle.None;

        VisualTreeAsset asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
            "Packages/com.distantlands.cozy.core/Editor/UI/Components/UXML/tooltip.uxml"
        );

        asset.CloneTree(this);
        MessageBox.text = _message;
    }
}