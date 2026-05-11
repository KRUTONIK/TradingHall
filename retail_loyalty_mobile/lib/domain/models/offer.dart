import 'package:equatable/equatable.dart';

class Offer extends Equatable {
  final int id;
  final String statusType;
  final String? code;
  final int? ownerCustomerId;
  final String name;
  final String? description;
  final DateTime startDate;
  final DateTime endDate;
  final String discountType;
  final double discountValue;
  final String bonusAccrualType;
  final double bonusValue;
  final String applicability;
  final int? targetProductId;
  final int? targetCategoryId;
  final double minReceiptAmount;
  final String? ownerCustomerPhone;
  final String? targetProductName;
  final String? targetCategoryName;
  final String? targetText;

  const Offer({
    required this.id,
    required this.statusType,
    required this.code,
    required this.ownerCustomerId,
    required this.name,
    required this.description,
    required this.startDate,
    required this.endDate,
    required this.discountType,
    required this.discountValue,
    required this.bonusAccrualType,
    required this.bonusValue,
    required this.applicability,
    required this.targetProductId,
    required this.targetCategoryId,
    required this.minReceiptAmount,
    required this.ownerCustomerPhone,
    required this.targetProductName,
    required this.targetCategoryName,
    required this.targetText,
  });

  bool get isCoupon => code != null && code!.trim().isNotEmpty;

  @override
  List<Object?> get props => [
        id,
        statusType,
        code,
        ownerCustomerId,
        name,
        description,
        startDate,
        endDate,
        discountType,
        discountValue,
        bonusAccrualType,
        bonusValue,
        applicability,
        targetProductId,
        targetCategoryId,
        minReceiptAmount,
        ownerCustomerPhone,
        targetProductName,
        targetCategoryName,
        targetText,
      ];
}
