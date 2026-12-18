using AutoMapper;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Request;

namespace AppDelicare.Services.Mapping
{
	public class AutoMapperConfiguraion : Profile
    {
		public AutoMapperConfiguraion()
        {
            CreateMap<ObjectMenuRequest, ObjectMenu>();
            CreateMap<UserGroupRequest, UserGroup>();
            CreateMap<UserRequest, User>();
            CreateMap<UserRoleRequest, UserRole>();
            CreateMap<LocationTrackingRequest, LocationTracking>();
            CreateMap<AuditChangeRequest, AuditChange>();
            CreateMap<UserClaimRequest, UserClaim>();
			//Custom
			CreateMap<PatientDetailRequest, PatientDetail>();
			CreateMap<MedicalExaminationRequest, MedicalExamination>();
			CreateMap<MedicineWarehouseRequest, MedicineWarehouse>();
			CreateMap<SupplierRequest, Supplier>();
			CreateMap<UnitMeasureRequest, UnitMeasure>();
			CreateMap<AdministrativeDistrictRequest, AdministrativeDistrict>();
			CreateMap<AdministrativeProvinceRequest, AdministrativeProvince>();
			CreateMap<AdministrativeRegionRequest, AdministrativeRegion>();
			CreateMap<AdministrativeUnitRequest, AdministrativeUnit>();
			CreateMap<AdministrativeWardRequest, AdministrativeWard>();
			CreateMap<PersonRequest, Person>();
			CreateMap<TestDemoRequest, TestDemo>();
			CreateMap<PatientRequest, Patient>();
			//App
            CreateMap<CustomerRequest, Customer>();
            CreateMap<EmployeeRequest, Employee>();
            //AppKitchen
            CreateMap<CompanyRequest, Company>();
            CreateMap<OrganizationUnitRequest, OrganizationUnit>();
            CreateMap<PositionRequest, Position>();
            CreateMap<ShiftRequest, Shift>();
            CreateMap<EmployeeRequest, Employee>();
            CreateMap<CustomerRequest, Customer>();
            CreateMap<CustomerContactRequest, CustomerContact>();
            CreateMap<CustomerDeliveryLocationRequest, CustomerDeliveryLocation>();
            // CUST-1.A (D-205 h): Customer/GetById trả kèm người liên hệ + điểm giao.
            CreateMap<Customer, Model.Model.CustomerDetailModel>().ForMember(x => x.ListContact, o => o.Ignore()).ForMember(x => x.ListLocation, o => o.Ignore());
            CreateMap<CustomerDeliveryLocation, Model.Model.CustomerLocationDetailModel>().ForMember(x => x.IsUsed, o => o.Ignore());
            CreateMap<SupplierRequest, Supplier>();
            CreateMap<IngredientCategoryRequest, IngredientCategory>();
            CreateMap<UomConversionRequest, UomConversion>();
            // SCB-1.2 (GAP-SCB-02): form / nhập Excel cũ không gửi cần sơ chế / hạn giữ → giữ giá trị đang có (0 giờ = bỏ hạn giữ – xử lý ở service).
            CreateMap<IngredientRequest, Ingredient>()
                .ForMember(d => d.RequiresPrep, o => o.Condition(s => s.RequiresPrep.HasValue))
                .ForMember(d => d.KitchenHoldHours, o => o.Condition(s => s.KitchenHoldHours.HasValue));
            CreateMap<SupplierMaterialRequest, SupplierMaterial>();
            CreateMap<MaterialLotRequest, MaterialLot>();
            CreateMap<DishCategoryRequest, DishCategory>();
            CreateMap<DishRequest, Dish>();
            CreateMap<RecipeRequest, Recipe>();
            CreateMap<RecipeLineRequest, RecipeLine>();
            CreateMap<MenuRequest, Menu>();
            CreateMap<MenuLineRequest, MenuLine>();
            CreateMap<MenuAssignmentRequest, MenuAssignment>();
            CreateMap<ContractRequest, Contract>();
            CreateMap<ContractMealRequest, ContractMeal>();
            CreateMap<PricePolicyRequest, PricePolicy>();
            CreateMap<ForecastRequest, Forecast>();
            CreateMap<OrderRequest, Order>();
            CreateMap<OrderLineRequest, OrderLine>();
            CreateMap<MaterialRequirementRequest, MaterialRequirement>();
            CreateMap<PurchaseRequestRequest, PurchaseRequest>();
            CreateMap<PurchaseRequestLineRequest, PurchaseRequestLine>();
            CreateMap<PurchaseOrderRequest, PurchaseOrder>();
            CreateMap<PurchaseOrderLineRequest, PurchaseOrderLine>();
            CreateMap<GoodsReceiptRequest, GoodsReceipt>();
            CreateMap<GoodsReceiptLineRequest, GoodsReceiptLine>();
            CreateMap<QcInspectionRequest, QcInspection>();
            CreateMap<QcInspectionLineRequest, QcInspectionLine>();
            CreateMap<WarehouseRequest, Warehouse>();
            CreateMap<StorageZoneRequest, StorageZone>();
            CreateMap<StorageLocationRequest, StorageLocation>();
            CreateMap<InventoryPolicyRequest, InventoryPolicy>();
            CreateMap<InventoryTransactionRequest, InventoryTransaction>();
            CreateMap<InventoryBalanceRequest, InventoryBalance>();
            CreateMap<StockCountRequest, StockCount>();
            CreateMap<StockCountLineRequest, StockCountLine>();
            CreateMap<ProductionPlanRequest, ProductionPlan>();
            CreateMap<ProductionPlanLineRequest, ProductionPlanLine>();
            CreateMap<ProductionOrderRequest, ProductionOrder>();
            CreateMap<MaterialReservationRequest, MaterialReservation>();
            CreateMap<MaterialIssueRequest, MaterialIssue>();
            CreateMap<MaterialIssueLineRequest, MaterialIssueLine>();
            CreateMap<ProductionBatchRequest, ProductionBatch>();
            CreateMap<ProductionOutputRequest, ProductionOutput>();
            CreateMap<PackingOrderRequest, PackingOrder>();
            CreateMap<PackingResultRequest, PackingResult>();
            CreateMap<DeliveryRouteRequest, DeliveryRoute>();
            CreateMap<DeliveryOrderRequest, DeliveryOrder>();
            CreateMap<DeliveryLoadingRequest, DeliveryLoading>();
            CreateMap<DeliveryExecutionRequest, DeliveryExecution>();
            CreateMap<ProofOfDeliveryRequest, ProofOfDelivery>();
            CreateMap<ContainerReturnRequest, ContainerReturn>();
            CreateMap<ReturnInspectionRequest, ReturnInspection>();
            CreateMap<CleaningBatchRequest, CleaningBatch>();
            CreateMap<OrderReconciliationRequest, OrderReconciliation>();
            CreateMap<MaterialConsumptionVarianceRequest, MaterialConsumptionVariance>();
            CreateMap<StandardCostRequest, StandardCost>();
            CreateMap<ActualCostRequest, ActualCost>();
            CreateMap<MealCostRequest, MealCost>();
        }
    }
}
