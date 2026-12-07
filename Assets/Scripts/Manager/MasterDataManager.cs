using UnityEngine;

public class MasterDataManager : MonoBehaviour
{
    [Header("マスターアセット")]
    public VisitorData visitorMaster;
    public BusinessCardData businessCardMaster;
    public EmployeeIDCardData employeeIDCardMaster;
    public WorkOrderData workOrderMaster;
    public VisitorDialogueData dialogueData;
    public RuleConfig ruleConfig;
    public MemoData memoData;
    public ScenarioScheduleData scenarioScheduleData;
    public VisitorScheduleConfig visitorScheduleConfig;
    public ShopData shopData;
    public GameEventData gameEventData;
    public SystemFlagData systemFlagData;
    public TutorialData tutorialData;

    public T GetDocumentDetail<T>(DocumentType type, int index) where T : DocumentDetailBase
    {
        switch (type)
        {
            case DocumentType.BusinessCard:
                if (businessCardMaster == null)
                {
                    return null;
                }
                return businessCardMaster.BusinessCardDetails[index] as T;
            
            case DocumentType.EmployeeIDCard:
                if (employeeIDCardMaster == null)
                {
                    return null;
                }
                return employeeIDCardMaster.EmployeeIDCardDetails[index] as T;

            case DocumentType.WorkOrder:
                if (workOrderMaster == null)
                {
                    return null;
                }
                return workOrderMaster.WorkOrderDetails[index] as T;

            default:
                Debug.LogWarning($"{type} に対するアセットが MasterDataManager で定義されていません。");
                return null;
        }
    }
    
    public VisitorInfo GetVisitorInfo(int index)
    {
        if (visitorMaster != null && index >= 0 && index < visitorMaster.visitors.Count)
        {
            return visitorMaster.visitors[index];
        }
        return default;
    }
}
