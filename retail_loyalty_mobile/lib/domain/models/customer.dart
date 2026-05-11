import 'package:equatable/equatable.dart';

class Customer extends Equatable {
  final int id;
  final String phone;
  final String name;
  final double bonusBalance;

  const Customer({
    required this.id,
    required this.phone,
    required this.name,
    required this.bonusBalance,
  });

  @override
  List<Object?> get props => [id, phone, name, bonusBalance];
}
