import 'package:retail_loyalty_mobile/data/dtos/history_item_dto.dart';
import 'package:retail_loyalty_mobile/domain/models/history_item.dart';

extension HistoryMapper on HistoryItemDto {
  BonusHistoryItem toDomain() => BonusHistoryItem(
        id: id,
        customerId: customerId,
        purchaseId: purchaseId,
        operationType: operationType,
        amount: amount,
        balanceBefore: balanceBefore,
        balanceAfter: balanceAfter,
        source: source,
        description: description,
        performedBy: performedBy,
        performedRole: performedRole,
        createdAt: createdAt,
      );
}
